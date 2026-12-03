using System.Threading.Channels;
using RoofingCRM.Services.Interfaces.Notifications;

namespace RoofingCRM.Services.Notifications
{
    /// <summary>
    /// The <see cref="INotificationService"/> requests use: it queues the email and returns straight away,
    /// so a slow SMTP server never holds up the response. <see cref="NotificationWorker"/> sends it.
    /// </summary>
    public sealed class QueuedNotificationService(NotificationQueue queue) : INotificationService
    {
        // The request's token is not passed on: the email must still go after the response is sent.
        public Task ClaimSubmittedAsync(int claimId, int actorUserId, CancellationToken token) =>
            queue.Enqueue(claimId, (n, ct) => n.ClaimSubmittedAsync(claimId, actorUserId, ct));

        public Task InfoRequestedAsync(int claimId, string message, int actorUserId, CancellationToken token) =>
            queue.Enqueue(claimId, (n, ct) => n.InfoRequestedAsync(claimId, message, actorUserId, ct));

        public Task FindingsSentAsync(int claimId, int actorUserId, CancellationToken token) =>
            queue.Enqueue(claimId, (n, ct) => n.FindingsSentAsync(claimId, actorUserId, ct));
    }

    /// <summary>In-memory queue of notifications waiting to be sent. Emails still queued when the app stops are lost.</summary>
    public sealed class NotificationQueue
    {
        public sealed record Item(int ClaimId, Func<NotificationService, CancellationToken, Task> Send);

        private readonly Channel<Item> _channel = Channel.CreateUnbounded<Item>(new UnboundedChannelOptions { SingleReader = true });

        public ChannelReader<Item> Reader => _channel.Reader;

        public Task Enqueue(int claimId, Func<NotificationService, CancellationToken, Task> send)
        {
            _channel.Writer.TryWrite(new Item(claimId, send)); // unbounded: always succeeds
            return Task.CompletedTask;
        }
    }

    /// <summary>Sends queued notifications one at a time, each in its own DI scope (the repositories are scoped).</summary>
    public sealed class NotificationWorker(NotificationQueue queue, IServiceScopeFactory scopes, ILogger<NotificationWorker> logger)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await foreach (var item in queue.Reader.ReadAllAsync(stoppingToken))
                {
                    try
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        var notifications = scope.ServiceProvider.GetRequiredService<NotificationService>();
                        await item.Send(notifications, stoppingToken); // NotificationService logs its own failures
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Notification failed for claim {ClaimId}", item.ClaimId);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // shutting down
            }
        }
    }
}
