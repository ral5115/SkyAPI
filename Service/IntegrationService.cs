using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SkyApi.Model;
using SkyApi.Repository;
using SkyApi.Repository.Contracts;
using SkyApi.Service.Contracts;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SkyApi.Service
{
    public class IntegrationService : IIntegrationService
    {
        private IPlaneBuilderService _planeBuilder;
        private IWSSiesaService _wsSiesa;
        private IConectorStructRepository _conectorRepository;
        private IApiMonitorRepository _apiMonitorRepository;
        private IConfiguration _configuration;
        private ILogger<IntegrationService> _logger;

        private const string SuccessMessage = "Importacion Exitosa";
        private const int DefaultRetryDelayMinutes = 5;

        public IntegrationService(IPlaneBuilderService planeBuilder, IWSSiesaService wsSiesa,
                                    IConectorStructRepository conectorRepository,
                                    IApiMonitorRepository apiMonitorRepository,
                                    IConfiguration configuration,
                                    ILogger<IntegrationService> logger)
        {
            _planeBuilder = planeBuilder;
            _wsSiesa = wsSiesa;
            _conectorRepository = conectorRepository;
            _apiMonitorRepository = apiMonitorRepository;
            _configuration = configuration;
            _logger = logger;

        }

        public async Task<string> ExecuteIntegration(List<JObject> value)
        {
            string response;
            string? xmlEnviado = null;

            try
            {
                //llama la estructura del conector
                DataSet structure = _conectorRepository.GetStruct();
                //Crea el plano
                string Plano = _planeBuilder.BuildPlane(value, structure);
                xmlEnviado = Plano;
                //Crea plano sin etiquetas
                String PlanoSinEtiquetas = Plano.Replace("<Linea>", "").Replace("</Linea>", "");
                //Extrae compañia
                string cia = PlanoSinEtiquetas.Substring(17, 1);                
                //Envio de informacion por web service de Siesa
                response = _wsSiesa.SendInformationWS(Plano, cia);

            }
            catch (Exception e)
            {

                response = e.Message;
            }

            if (response != SuccessMessage)
            {
                await RegisterFailure(value, response, xmlEnviado);
            }

            return response;
        }

        private static string? BuildTransactionId(List<JObject> value)
        {
            JObject? first = value?.FirstOrDefault();
            if (first == null)
            {
                return null;
            }

            string?[] parts =
            {
                first["Conector"]?.ToString(),
                first["f4294_consec_docto"]?.ToString(),
                first["f4294_id_tercero_prov"]?.ToString(),
                first["f4294_id_sucursal_prov"]?.ToString()
            };

            if (parts.Any(string.IsNullOrWhiteSpace))
            {
                return null;
            }

            return string.Join("-", parts);
        }

        private async Task RegisterFailure(List<JObject> value, string error, string? xmlEnviado)
        {
            try
            {
                int delayMinutes = _configuration.GetValue<int?>("FailureMonitoring:RetryDelaysMinutes:0")
                    ?? _configuration.GetValue<int?>("FailureMonitoring:RetryDelayMinutes")
                    ?? DefaultRetryDelayMinutes;
                DateTime now = DateTime.UtcNow;

                var record = new ApiMonitorRecord
                {
                    IdTransaction = BuildTransactionId(value),
                    PayloadJson = JsonConvert.SerializeObject(value),
                    XmlEnviado = xmlEnviado,
                    ErrorDetalle = error ?? string.Empty,
                    FechaCreacion = now,
                    UltimoIntento = now,
                    ProximoIntento = now.AddMinutes(delayMinutes)
                };

                await _apiMonitorRepository.InsertFailureAsync(record);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not record failed transaction in api_monitor.");
            }
        }
    }
}
