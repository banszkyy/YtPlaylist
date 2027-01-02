using System.Collections.Immutable;
using System.Diagnostics;
using Google.Apis.YouTube.v3;
using YoutubeExplode.Search;

namespace YtPlaylist;

static class YouTubeUtils
{
    public static async Task<bool> RemoveFromPlaylist(YouTubeService client, string playlistId, string videoId, CancellationToken cancellationToken = default)
    {
        PlaylistItemsResource.ListRequest listRequest = client.PlaylistItems.List("id,snippet");
        listRequest.PlaylistId = playlistId;
        listRequest.VideoId = videoId;
        listRequest.MaxResults = 1;

        Google.Apis.YouTube.v3.Data.PlaylistItemListResponse listResponse = await listRequest.ExecuteAsync(cancellationToken);
        Google.Apis.YouTube.v3.Data.PlaylistItem? item = listResponse.Items?.FirstOrDefault();

        if (item == null)
        {
            return false;
        }

        PlaylistItemsResource.DeleteRequest deleteRequest = client.PlaylistItems.Delete(item.Id);
        await deleteRequest.ExecuteAsync(cancellationToken);

        return true;
    }

    public static async Task<YouTubeMedia?> Match(MusicMeta meta, IUploadedMedia? media, FileWriter? logWriter, Library? library, YoutubeExplode.YoutubeClient client, AppArguments arguments, CancellationToken cancellationToken = default)
    {
        MetaSimilarity bestSimilarity = MetaSimilarity.None;
        YouTubeMedia? best = null;
        ImmutableDictionary<int, string?> equivalentsAccentsMap = Confusables.CombineMaps(Confusables.Equivalents, Confusables.Accents);

        int max = 5;
        await foreach (VideoSearchResult video in client.Search.GetVideosAsync(string.Join(' ', (string[])[
            ..meta.Performers,
            ..meta.RemixedBy is null ? (IEnumerable<string>)[] : [meta.RemixedBy, "remix"],
            ..meta.Title is null ? (IEnumerable<string>)[] : [meta.Title],
        ]).Trim(), cancellationToken))
        {
            if (--max < 0) break;

            MusicMeta ytMeta = MetaGuesser.Guess(video);
            MetaSimilarity similarity = MetaGuesser.Similarity(Confusables.Replace(meta, equivalentsAccentsMap), Confusables.Replace(ytMeta, equivalentsAccentsMap), StringComparison.InvariantCultureIgnoreCase, 3);

            if (media is not null && media.Duration.HasValue && video.Duration.HasValue)
            {
                double durationSecDiff = Math.Abs(video.Duration.Value.TotalSeconds - media.Duration.Value.TotalSeconds);
                if (durationSecDiff <= 1)
                {
                    similarity |= MetaSimilarity.DurationMatches;
                }
                else if (durationSecDiff <= 5)
                {
                    similarity |= MetaSimilarity.DurationSomewhatMatches;
                }
            }
            else
            {
                similarity |= MetaSimilarity.DurationMatches;
            }

            if (similarity > bestSimilarity)
            {
                bestSimilarity = similarity;
                best = new YouTubeMedia(video);
            }
        }

        if (best is not null && bestSimilarity >= MetaSimilarity.AcceptableMatch)
        {
            return best;
        }
        else
        {
            return null;
        }
    }
}