using SkyApi.Model;

namespace SkyApi.Repository.Contracts
{
    public interface IApiMonitorRepository
    {
        Task InsertFailureAsync(ApiMonitorRecord record, CancellationToken cancellationToken = default);

        Task MarkTransactionSucceededAsync(string transactionId, DateTime attemptedAtUtc,
            CancellationToken cancellationToken = default);
    }

    public interface IApiMonitorClaimRepository
    {
        Task<IReadOnlyList<ApiMonitorRecord>> ClaimNextDueAsync(CancellationToken cancellationToken = default);
    }

    public interface IApiMonitorProcessingRepository : IApiMonitorClaimRepository
    {
        Task<int> RecoverStaleClaimsAsync(DateTime staleBeforeUtc, CancellationToken cancellationToken = default);

        Task<bool> MarkInvalidXmlAsync(long id, DateTime claimedAtUtc, string errorDetail,
            CancellationToken cancellationToken = default);

        Task<bool> MarkExhaustedAsync(long id, DateTime claimedAtUtc, CancellationToken cancellationToken = default);

        // Returns false if the row no longer matches the original claim.
        Task<bool> MarkSucceededAsync(long id, DateTime claimedAtUtc, DateTime attemptedAtUtc,
            CancellationToken cancellationToken = default);

        // A null next attempt marks the row exhausted; false means the claim no longer matches.
        Task<bool> MarkFailedAsync(long id, DateTime claimedAtUtc, DateTime attemptedAtUtc,
            string errorDetail, DateTime? nextAttemptUtc, CancellationToken cancellationToken = default);
    }
}
