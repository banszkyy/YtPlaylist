using System.Numerics;
using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Logger;
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace YtPlaylist;

sealed class StyleAnalyzerPipelineTask : IPipelineTask<MusicFile>
{
    const int SampleRate = 16000;
    const int N = 512;
    const int Hop = 256;
    const int Bands = 96;
    const int Patch = 128;
    const int PatchHop = 62;
    const int M = N / 2;

    readonly AppArgumentsSync arguments;
    readonly InferenceSession session;

    readonly float[] _window;
    readonly ImmutableArray<float> _cos, _sin; // e^(-2*pi*i*k/N)
    readonly ImmutableArray<int> _rev; // bit reversal
    readonly ImmutableArray<int> _first; // first non-zero bin
    readonly ImmutableArray<ImmutableArray<float>> _weights; // non-zero weights only
    readonly ImmutableArray<string> _labels;

    public StyleAnalyzerPipelineTask(AppArgumentsSync arguments, string onnxModelFilepath, string onnxModelMetaFilepath)
    {
        this.arguments = arguments;
        session = new InferenceSession(onnxModelFilepath);
        using JsonDocument meta = JsonDocument.Parse(File.ReadAllText(onnxModelMetaFilepath));
        _labels = [.. meta.RootElement.GetProperty("classes").EnumerateArray().Select(e => e.GetString()!)];

        _window = new float[N];
        for (int i = 0; i < N; i++)
        {
            _window[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1)));
        }

        float[] _cos = new float[M], _sin = new float[M]; // e^(-2*pi*i*k/N)
        int[] _rev = new int[M];
        for (int k = 0; k < M; k++)
        {
            _cos[k] = (float)Math.Cos(2 * Math.PI * k / N);
            _sin[k] = (float)-Math.Sin(2 * Math.PI * k / N);
            for (int b = 0, v = k; b < 8; b++, v >>= 1) // 8 = log2(M)
            {
                _rev[k] = (_rev[k] << 1) | (v & 1);
            }
        }
        this._cos = ImmutableCollectionsMarshal.AsImmutableArray(_cos);
        this._sin = ImmutableCollectionsMarshal.AsImmutableArray(_sin);
        this._rev = ImmutableCollectionsMarshal.AsImmutableArray(_rev);

        double step = Math.Log(6.4) / 27;
        double ToMel(double f) => f < 1000 ? f * 3 / 200 : 15 + Math.Log(f / 1000) / step;
        double ToHz(double m) => m < 15 ? m * 200 / 3 : 1000 * Math.Exp((m - 15) * step);
        double[] edges = Enumerable.Range(0, Bands + 2).Select(i => ToHz(ToMel(8000) * i / (Bands + 1))).ToArray();

        int[] _first = new int[Bands];
        ImmutableArray<float>[] _weights = new ImmutableArray<float>[Bands];
        for (int b = 0; b < Bands; b++)
        {
            double lo = edges[b], c = edges[b + 1], hi = edges[b + 2];
            ImmutableArray<float> all = [.. Enumerable.Range(0, M + 1).Select(k =>
            {
                double f = (double)k * SampleRate / N;
                return (float)(Math.Max(0, Math.Min((f - lo) / (c - lo), (hi - f) / (hi - c))) * 2 / (hi - lo));
            })];
            int first = all.Index().First(w => w.Item > 0).Index;
            int last = all.Index().Last(w => w.Item > 0).Index;
            _first[b] = Math.Max(first, 0);
            _weights[b] = first < 0 ? [] : all[first..(last + 1)];
        }
        this._first = ImmutableCollectionsMarshal.AsImmutableArray(_first);
        this._weights = ImmutableCollectionsMarshal.AsImmutableArray(_weights);
    }

    public void Dispose()
    {
        session.Dispose();
    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
    }

    float[] Mel(ReadOnlySpan<float> samples, out int frames)
    {
        frames = samples.Length / Hop + 1;
        float[] mel = new float[frames * Bands];
        Span<float> frame = stackalloc float[N];
        Span<float> re = stackalloc float[M], im = stackalloc float[M];
        Span<float> power = stackalloc float[M + 1];

        for (int t = 0; t < frames; t++)
        {
            int start = t * Hop - N / 2;
            if (start >= 0 && start + N <= samples.Length)
            {
                ReadOnlySpan<float> src = samples.Slice(start, N);
                for (int i = 0; i < N; i += Vector<float>.Count) // N is a multiple of Count
                {
                    (new Vector<float>(src[i..]) * new Vector<float>(_window, i)).CopyTo(frame[i..]);
                }
            }
            else
            {
                for (int i = 0; i < N; i++)
                {
                    int j = start + i;
                    frame[i] = (uint)j < (uint)samples.Length ? samples[j] * _window[i] : 0;
                }
            }

            PowerSpectrum(frame, re, im, power);

            Span<float> row = mel.AsSpan(t * Bands, Bands);
            for (int b = 0; b < Bands; b++)
            {
                ImmutableArray<float> w = _weights[b];
                float e = 0;
                for (int i = 0, k = _first[b]; i < w.Length; i++, k++) e += w[i] * power[k];
                row[b] = MathF.Log10(1 + 10000 * e);
            }
        }

        return mel;
    }

    void PowerSpectrum(ReadOnlySpan<float> samples, Span<float> re, Span<float> im, Span<float> power)
    {
        for (int i = 0; i < M; i++)
        {
            int r = _rev[i];
            re[r] = samples[2 * i];
            im[r] = samples[2 * i + 1];
        }

        for (int len = 2; len <= M; len <<= 1)
        {
            int half = len >> 1, stride = N / len;
            for (int j = 0; j < half; j++)
            {
                float wr = _cos[j * stride], wi = _sin[j * stride];
                for (int a = j; a < M; a += len)
                {
                    int b = a + half;
                    float tr = re[b] * wr - im[b] * wi, ti = re[b] * wi + im[b] * wr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                }
            }
        }

        // Untangle: samples[k] = Even[k] + e^(-2*pi*i*k/N) Odd[k]
        float dc = re[0] + im[0], ny = re[0] - im[0];
        power[0] = dc * dc;
        power[M] = ny * ny;

        for (int k = 1; k < M; k++)
        {
            float er = 0.5f * (re[k] + re[M - k]), ei = 0.5f * (im[k] - im[M - k]);
            float or = 0.5f * (im[k] + im[M - k]), oi = 0.5f * (re[M - k] - re[k]);
            float xr = er + _cos[k] * or - _sin[k] * oi;
            float xi = ei + _cos[k] * oi + _sin[k] * or;
            power[k] = xr * xr + xi * xi;
        }
    }

    float[] Classify(float[] mel, int frames)
    {
        int count = Math.Max(1, (frames - Patch) / PatchHop + 1);
        float[] sum = new float[_labels.Length];
        for (int first = 0; first < count; first += 64)
        {
            int n = Math.Min(64, count - first);
            DenseTensor<float> input = new([n, Patch, Bands]);
            for (int p = 0; p < n; p++)
            {
                int f = (first + p) * PatchHop;
                int len = Math.Min(Patch, frames - f);        // short tracks stay zero-padded
                mel.AsSpan(f * Bands, len * Bands).CopyTo(input.Buffer.Span[(p * Patch * Bands)..]);
            }
            using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> result = session.Run([NamedOnnxValue.CreateFromTensor("melspectrogram", input)]);
            int i = 0;
            foreach (float v in result.First(r => r.Name == "activations").AsEnumerable<float>())
            {
                sum[i++ % _labels.Length] += v;
            }
        }
        return [.. sum.Select(s => s / count)];
    }

    static int[] Top(float[] scores, float floor, int maxCount)
    {
        (float score, int index)[] top = [.. scores
            .Select((score, index) => (score, index))
            .OrderByDescending(x => x.score)
            .Take(maxCount + 1)
        ];

        return [.. top
            .Take(Enumerable.Range(1, top.Length - 1).MaxBy(k => top[k - 1].score - top[k].score))
            .Where(x => x.score >= floor)
            .Select(x => x.index)
        ];
    }

    public async Task Process(MusicFile musicFile, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        if (!File.Exists(musicFile.Path)) return;
        if (musicFile.Playlist.Title == "BGM Long") return;

        Log.Debug($"Analyzing style of [{musicFile.Playlist.Title}] {musicFile.Meta}");
        float[] samples;
        try
        {
            samples = FFMPEG.FFMPEG.Decode(musicFile.Path, SampleRate);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return;
        }

        float[] mel = Mel(samples, out int frames);
        if (cancellationToken.IsCancellationRequested) return;

        float[] rawScores = Classify(mel, frames);
        if (cancellationToken.IsCancellationRequested) return;

        int[] topScores = Top(rawScores, 0.1f, 4);
        (float Score, string Label)[] scores = [.. topScores.Select(i => (rawScores[i], _labels[i]))];
        Array.Sort(scores, (a, b) => b.Score.CompareTo(a.Score));

        Log.Info($"[{musicFile.Playlist.Title}] {musicFile.Meta} --- {(scores.Length > 0 ? string.Join(" --- ", scores.Select(v => $"{v.Score:#.00} : {v.Label}")) : "Uncertain")}");
    }
}
