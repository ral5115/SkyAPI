using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json.Linq;
using SkyApi.Model;
using SkyApi.Service;
using SkyApi.Service.Contracts;
using System.Text;

namespace SkyApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SiesaController : ControllerBase
    {
        IWSSiesaService _wsSiesa;
        IPlaneBuilderService _planeBuild;
        StringBuilder plane = new StringBuilder();
        int consectLine = 1;
        public static IConfiguration Configuration { get; set; }

        //TODO create constructor with dependency injection

        // POST api/values
        [HttpPost]
        [Authorize]
        public string Post([FromBody] List<JObject> value)
        {


            string result;
            return null;

            //try
            //{
            //    //llama la estructura del conector
            //    DataSet structure = new DataSet();
            //    SQLTransaction ejecutar = new SQLTransaction();
            //    structure = ejecutar.GetStruct();

            //    //Recorre secciones para crear e plano
            //    _planeBuild = new PlaneBuilderService();
            //    if (value != null)
            //    {
            //        plane.Append(_planeBuild.BuildInitial(structure, value[0]));//construye linea inicial

            //        for (int j = 0; j < value.Count; j++)//recorre la lista de registros a enviar
            //        {

            //            string ConectorType = (string)value[j]["Conector"];//extrae el nombre del conector
            //            JObject json = value[j];//extrae json del conector a enviar

            //            plane.Append(_planeBuild.BuildMasters(structure, json, ref consectLine));//construye encabezados o maestros
            //            string Pano = plane.ToString();
            //            plane.Append(_planeBuild.BuildDetails(structure, json, ref consectLine));//construye movimientos


            //        }

            //        plane.Append(_planeBuild.BuildFinal(structure, value[0], ref consectLine));//construye linea final

            //        //Arma el plano
            //        string Plano = plane.ToString();
            //        //Crea plano sin etiquetas
            //        String PlanoSinEtiquetas = Plano.Replace("<Linea>", "").Replace("</Linea>", "");
            //        //Extrae compañia
            //        string cia = PlanoSinEtiquetas.Substring(17, 1);

            //        //Inicializa el archivo de configuracion
            //        var builder = new ConfigurationBuilder().SetBasePath(Directory.GetCurrentDirectory()).AddJsonFile("appsettings.json");
            //        Configuration = builder.Build();

            //        //Genera plano en carpeta publica si esta el parametro en True
            //        if (Configuration.GetSection("GeneratePlane").Value.Equals("True"))
            //        {
            //            var SavePlane = new StreamWriter($@"C:\Users\Public\Documents\Pedido{DateTime.Now.ToString("ddMMyyyy")}.txt");
            //            SavePlane.WriteLine(PlanoSinEtiquetas);
            //            SavePlane.Close();
            //        }

            //        //Envio de informacion por web service de Siesa
            //        result = _wsSiesa.SendInformationWS(Plano, cia);
            //        return result;
            //    }
            //    return "No se envio ningun Body..";

            //}
            //catch (Exception e)
            //{

            //    return e.Message;
            //}


        }

        [Route("Query")]
        [HttpPost]
        [Authorize]
        public IActionResult Post([FromBody] QueryWSSiesa value)
        {
            try
            {
                _wsSiesa = new WSSiesaService();
                return Ok(_wsSiesa.SendQueryWS(value));
            }
            catch (Exception e)
            {

                return BadRequest(e.Message);
            }

        }

        [HttpGet]
        [Authorize]
        public string Get()
        {
            return "Servicio SKYApi Ejecutandose...";
        }
    }
}
