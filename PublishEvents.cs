using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;


namespace MatchZy
{
    public partial class MatchZy
    {
        // One client for all events (a new HttpClient per event can exhaust sockets on a busy server). Headers are set per
        // request because each match can have its own remote log URL and header.
        private static readonly HttpClient eventHttpClient = new() { Timeout = TimeSpan.FromSeconds(60) };

        // One at a time per URL, so that a late map_result still comes before its series_end.
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> resultQueues = new();

        // target: where to send the event. Pass CurrentRemoteLogTarget() captured before a match reset, so the event still goes to
        // the match's URL; by default the current match's settings are used.
        public async Task SendEventAsync(MatchZyEvent @event, RemoteLogTarget? target = null)
        {
            try
            {
                target ??= CurrentRemoteLogTarget();
                if (string.IsNullOrEmpty(target.Url)) return;

                // A lost result cannot be recovered from later events, so it is sent again while the receiver is down (e.g. restarting).
                if (@event is not (MapResultEvent or MatchZySeriesResultEvent))
                {
                    await TrySendEventAsync(@event, target);
                    return;
                }
                SemaphoreSlim queue = resultQueues.GetOrAdd(target.Url, _ => new SemaphoreSlim(1, 1));
                await queue.WaitAsync();
                try
                {
                    var elapsed = Stopwatch.StartNew();
                    for (int attempt = 1; !await TrySendEventAsync(@event, target); attempt++)
                    {
                        if (EventRetryLogic.NextDelay(attempt, elapsed.Elapsed) is not { } delay) return;
                        await Task.Delay(delay);
                    }
                }
                finally
                {
                    queue.Release();
                }
            }
            catch (Exception e)
            {
                Log($"[SendEventAsync FATAL] Sending {@event.EventName} failed: {e.Message}");
            }
        }

        // false: worth sending again
        private async Task<bool> TrySendEventAsync(MatchZyEvent @event, RemoteLogTarget target)
        {
            try
            {
                string jsonString = JsonSerializer.Serialize(@event, @event.GetType());
                using var request = new HttpRequestMessage(HttpMethod.Post, target.Url)
                {
                    Content = new StringContent(jsonString, Encoding.UTF8, "application/json")
                };
                if (!string.IsNullOrEmpty(target.HeaderKey) && !string.IsNullOrEmpty(target.HeaderValue))
                {
                    request.Headers.TryAddWithoutValidation(target.HeaderKey, target.HeaderValue);
                }

                using var httpResponseMessage = await eventHttpClient.SendAsync(request);

                if (httpResponseMessage.IsSuccessStatusCode)
                {
                    Log($"[SendEventAsync] Sent {@event.EventName} to {MatchZySecurity.RedactUrl(target.Url)} ({(int)httpResponseMessage.StatusCode})");
                    return true;
                }
                else
                {
                    // The payload is only logged when sending fails, to help find what the panel rejected.
                    Log($"[SendEventAsync] Sending {@event.EventName} to {MatchZySecurity.RedactUrl(target.Url)} failed with status code: {httpResponseMessage.StatusCode}, ResponseContent: {await httpResponseMessage.Content.ReadAsStringAsync()}, Data: {jsonString}");
                    return !EventRetryLogic.IsTemporary((int)httpResponseMessage.StatusCode);
                }
            }
            catch (Exception e)
            {
                Log($"[SendEventAsync FATAL] Sending {@event.EventName} failed: {e.Message}");
                return false;
            }
        }
    }
}
