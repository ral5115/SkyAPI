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
        private StringBuilder _plane;
        public static IConfiguration Configuration { get; set; }
        int consectLine = 1;

        //public IntegrationService(IPlaneBuilderService planeBuilder, IWSSiesaService wsSiesa, 
        //                            IConectorStructRepository conectorRepository, StringBuilder plane)
        //{
        //    _planeBuilder = planeBuilder;
        //    _wsSiesa = wsSiesa;
        //    _conectorRepository = conectorRepository;
        //    _plane = plane;

        //}

        public string ExecuteIntegration(List<JObject> value)
        {
            string result;

            try
            {
                //llama la estructura del conector
                DataSet structure = new DataSet();
                _conectorRepository = new ConectorStructRepository();
                structure = _conectorRepository.GetStruct();

                //Recorre secciones para crear e plano
                _planeBuilder = new PlaneBuilderService();
                if (value != null)
                {
                    _plane.Append(_planeBuilder.BuildInitial(structure, value[0]));//construye linea inicial

                    for (int j = 0; j < value.Count; j++)//recorre la lista de registros a enviar
                    {

                        string ConectorType = (string)value[j]["Conector"];//extrae el nombre del conector
                        JObject json = value[j];//extrae json del conector a enviar

                        _plane.Append(_planeBuilder.BuildMasters(structure, json, ref consectLine));//construye encabezados o maestros
                        string Pano = _plane.ToString();
                        _plane.Append(_planeBuilder.BuildDetails(structure, json, ref consectLine));//construye movimientos


                    }

                    _plane.Append(_planeBuilder.BuildFinal(structure, value[0], ref consectLine));//construye linea final

                    //Arma el plano
                    string Plano = _plane.ToString();
                    //Crea plano sin etiquetas
                    String PlanoSinEtiquetas = Plano.Replace("<Linea>", "").Replace("</Linea>", "");
                    //Extrae compañia
                    string cia = PlanoSinEtiquetas.Substring(17, 1);

                    //Inicializa el archivo de configuracion
                    var builder = new ConfigurationBuilder().SetBasePath(Directory.GetCurrentDirectory()).AddJsonFile("appsettings.json");
                    Configuration = builder.Build();

                    //Genera plano en carpeta publica si esta el parametro en True
                    if (Configuration.GetSection("GeneratePlane").Value.Equals("True"))
                    {
                        var SavePlane = new StreamWriter($@"C:\Users\Public\Documents\Pedido{DateTime.Now.ToString("ddMMyyyy")}.txt");
                        SavePlane.WriteLine(PlanoSinEtiquetas);
                        SavePlane.Close();
                    }

                    //Envio de informacion por web service de Siesa
                    result = _wsSiesa.SendInformationWS(Plano, cia);
                    return result;
                }
                return "No se envio ningun Body..";

            }
            catch (Exception e)
            {

                return e.Message;
            }
        }
    }
}
