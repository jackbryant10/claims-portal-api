namespace RoofingCRM.Services.Interfaces.Notifications
{
    /// <summary>
    /// Workflow emails, sent after a status change has been committed and logged as a ClaimEvent.
    /// These never throw: a failed email must not fail a request whose change already happened.
    /// Requests get the queued implementation, so the returned task completes before the email is sent.
    /// </summary>
    public interface INotificationService
    {
        Task ClaimSubmittedAsync(int claimId, int actorUserId, CancellationToken token);
        Task InfoRequestedAsync(int claimId, string message, int actorUserId, CancellationToken token);
        Task FindingsSentAsync(int claimId, int actorUserId, CancellationToken token);
    }
}
