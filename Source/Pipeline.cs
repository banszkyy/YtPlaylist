using System.Collections.Immutable;
using System.Threading.Channels;
using Logger;

namespace YtPlaylist;

sealed class Pipeline<T>(IEnumerable<IPipelineTask<T>> tasks)
{
    sealed class PipelineTaskInstance(IPipelineTask<T> task)
    {
        public bool IsInitialized = false;
        public readonly IPipelineTask<T> Task = task;
    }

    readonly ImmutableArray<PipelineTaskInstance> TaskInstances = [.. tasks.Select(v => new PipelineTaskInstance(v))];

    public async Task RunOnAll(Channel<T> inputChannel, Channel<T>? outputChannel, CancellationToken cancellationToken)
    {
        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken token = cts.Token;

        List<Channel<T>> channels = [];
        channels.Add(inputChannel);
        for (int i = 0; i < TaskInstances.Length - 1; i++)
        {
            channels.Add(Channel.CreateBounded<T>(new BoundedChannelOptions(4)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = true,
            }));
        }
        if (outputChannel is not null)
        {
            channels.Add(outputChannel);
        }

        List<Task> tasks = [];

        for (int i = 0; i < TaskInstances.Length; i++)
        {
            PipelineTaskInstance proc = TaskInstances[i];
            ChannelReader<T> input = channels[i].Reader;
            ChannelWriter<T>? output = (i + 1 < channels.Count) ? channels[i + 1].Writer : null;
            int j = i;

            tasks.Add(RunAsync(async () =>
            {
                try
                {
                    await foreach (T item in input.ReadAllAsync(token))
                    {
                        if (!proc.IsInitialized)
                        {
                            await proc.Task.Initialize(token);
                            proc.IsInitialized = true;
                        }

                        try
                        {
                            await proc.Task.Process(item, token);
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex);
                            continue;
                        }

                        if (output is not null) await output.WriteAsync(item, token);
                    }
                    output?.Complete();
                }
                catch (Exception ex)
                {
                    output?.TryComplete(ex);
                    throw;
                }
            }, cts));
        }

        if (tasks.Count == 0)
        {
            tasks.Add(RunAsync(async () =>
            {
                ChannelReader<T> input = inputChannel.Reader;
                ChannelWriter<T>? output = outputChannel?.Writer;

                try
                {
                    await foreach (T item in input.ReadAllAsync(token))
                    {
                        if (output is not null) await output.WriteAsync(item, token);
                    }
                    output?.Complete();
                }
                catch (Exception ex)
                {
                    output?.TryComplete(ex);
                    throw;
                }
            }, cts));
        }

        Task all = Task.WhenAll(tasks);
        try
        {
            await all;
        }
        catch
        {
            Exception? root = all.Exception?.InnerExceptions.FirstOrDefault(e => e is not OperationCanceledException);
            if (root is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(root).Throw();
            throw;
        }
    }

    static async Task RunAsync(Func<Task> body, CancellationTokenSource cts)
    {
        try { await body(); }
        catch { cts.Cancel(); throw; }
    }
}
