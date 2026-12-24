using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc;
using SkyApi.Model;
using SkyApi.Repository.Contracts;

namespace SkyApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ApiMonitorController : ControllerBase
    {
        private readonly IApiMonitorQueryRepository _repository;
        private readonly ILogger<ApiMonitorController> _logger;

        public ApiMonitorController(IApiMonitorQueryRepository repository, ILogger<ApiMonitorController> logger)
        {
            _repository = repository;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<ApiMonitorPagina>> Get([FromQuery] ApiMonitorQuery query, CancellationToken cancellationToken)
        {
            if (query.FechaDesde.HasValue && query.FechaHasta.HasValue && query.FechaDesde > query.FechaHasta)
            {
                ModelState.AddModelError(nameof(query.FechaHasta), "La fecha final debe ser posterior o igual a la fecha inicial.");
                return ValidationProblem(ModelState);
            }

            var result = await _repository.GetPageAsync(query, cancellationToken);
            var items = result.Elementos.Select(record => new ApiMonitorItem(
                record.Id, record.IdTransaction, record.PayloadJson, record.XmlEnviado, record.Estado,
                ParseErrorDetalle(record.ErrorDetalle, record.Id), record.Intentos, record.FechaCreacion,
                record.UltimoIntento, record.ProximoIntento)).ToList();

            return Ok(new ApiMonitorPagina(items, result.Total, query.Pagina, query.TamanoPagina));
        }

        private IReadOnlyList<ApiMonitorError> ParseErrorDetalle(string detail, long id)
        {
            if (!detail.TrimStart().StartsWith("<", StringComparison.Ordinal))
            {
                return Mensaje(detail);
            }

            try
            {
                using var textReader = new StringReader(detail);
                using var reader = XmlReader.Create(textReader, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                });
                var document = XDocument.Load(reader);
                var rows = document.Descendants().Where(element => element.Name.LocalName == "Table").ToList();
                if (rows.Count == 0 && document.Root != null)
                {
                    rows.Add(document.Root);
                }

                return rows.Select(row => new ApiMonitorError(row.DescendantsAndSelf()
                    .Where(element => !element.HasElements)
                    .GroupBy(element => element.Name.LocalName, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key,
                        group => group.Count() == 1 ? (object)group.First().Value : group.Select(element => element.Value).ToArray(),
                        StringComparer.Ordinal))).ToList();
            }
            catch (XmlException ex)
            {
                _logger.LogWarning(ex, "Monitor record {RecordId} contains invalid error XML.", id);
                return Mensaje(detail);
            }
        }

        private static IReadOnlyList<ApiMonitorError> Mensaje(string detail)
        {
            return new[] { new ApiMonitorError(new Dictionary<string, object> { ["mensaje"] = detail }) };
        }
    }
}
