using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace SkyApi.Model
{
    public class ApiMonitorQuery
    {
        [Range(typeof(long), "1", "9223372036854775807")]
        public long? Id { get; set; }

        [StringLength(200, MinimumLength = 1)]
        public string? IdTransaction { get; set; }

        [StringLength(20, MinimumLength = 1)]
        public string? Estado { get; set; }

        public DateTimeOffset? FechaDesde { get; set; }
        public DateTimeOffset? FechaHasta { get; set; }

        [Range(1, int.MaxValue)]
        public int Pagina { get; set; } = 1;

        [Range(1, 100)]
        public int TamanoPagina { get; set; } = 20;
    }

    public record ApiMonitorResultado(IReadOnlyList<ApiMonitorRecord> Elementos, long Total);

    [JsonDictionary(NamingStrategyType = typeof(DefaultNamingStrategy))]
    public class ApiMonitorError : Dictionary<string, object>
    {
        public ApiMonitorError(IDictionary<string, object> campos) : base(campos, StringComparer.Ordinal) { }
    }

    public record ApiMonitorItem(
        long Id,
        string? IdTransaction,
        string PayloadJson,
        string? XmlEnviado,
        string Estado,
        IReadOnlyList<ApiMonitorError> ErrorDetalle,
        int Intentos,
        DateTime FechaCreacion,
        DateTime UltimoIntento,
        DateTime ProximoIntento);

    public record ApiMonitorPagina(IReadOnlyList<ApiMonitorItem> Elementos, long Total, int Pagina, int TamanoPagina);
}
