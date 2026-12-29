namespace Jellyfin.Plugin.DubbingActors.Tests;

/// <summary>Gives prepared answers in order, then behaves as if offline.</summary>
internal sealed class FakeWeb : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> _answers = new();

    public List<string> Requests { get; } = [];

    public bool TimesOut { get; set; }

    public Action? OnRequest { get; set; }

    public void Answer(params HttpResponseMessage[] answers) => Array.ForEach(answers, _answers.Enqueue);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri));
        OnRequest?.Invoke();
        if (TimesOut)
        {
            throw new TaskCanceledException("timeout");
        }

        return _answers.TryDequeue(out var answer) ? Task.FromResult(answer) : throw new HttpRequestException("offline");
    }
}
