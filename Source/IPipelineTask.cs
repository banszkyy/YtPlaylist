namespace YtPlaylist;

interface IPipelineTask<T> : IDisposable
{
    Task Initialize(CancellationToken cancellationToken);
    Task Process(T data, CancellationToken cancellationToken);
}