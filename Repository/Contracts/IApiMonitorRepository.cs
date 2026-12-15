using SkyApi.Model;

namespace SkyApi.Repository.Contracts
{
    public interface IApiMonitorRepository
    {
        Task InsertFailureAsync(ApiMonitorRecord record, CancellationToken cancellationToken = default);
    }
}
