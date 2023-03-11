using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;
using SkyApi.Repository;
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
        

        public IntegrationService(IPlaneBuilderService planeBuilder, IWSSiesaService wsSiesa,
                                    IConectorStructRepository conectorRepository)
        {
            _planeBuilder = planeBuilder;
            _wsSiesa = wsSiesa;
            _conectorRepository = conectorRepository;

        }

        public string ExecuteIntegration(List<JObject> value)
        {


            try
            {
                //llama la estructura del conector
                DataSet structure = _conectorRepository.GetStruct();
                //Crea el plano
                string Plano = _planeBuilder.BuildPlane(value, structure);              
                //Crea plano sin etiquetas
                String PlanoSinEtiquetas = Plano.Replace("<Linea>", "").Replace("</Linea>", "");
                //Extrae compañia
                string cia = PlanoSinEtiquetas.Substring(17, 1);                
                //Envio de informacion por web service de Siesa
                return _wsSiesa.SendInformationWS(Plano, cia);

            }
            catch (Exception e)
            {

                return e.Message;
            }
        }
    }
}
