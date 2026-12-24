using SkyApi.Model;

namespace SkyApi.Repository.Contracts
{
    public interface IApiMonitorQueryRepository
    {
        Task<ApiMonitorResultado> GetPageAsync(ApiMonitorQuery query, CancellationToken cancellationToken = default);
    }
}
