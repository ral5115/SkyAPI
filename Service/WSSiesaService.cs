using Microsoft.Extensions.Configuration;
using SkyApi.Model;
using SkyApi.Service.Contracts;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using wsSiesa;

namespace SkyApi.Service
{
    public class WSSiesaService : IWSSiesaService
    {
        public WSUNOEESoapClient wsSiesa;
        public IConfiguration Configuration;

        public WSSiesaService()
        {
            wsSiesa = new WSUNOEESoapClient(WSUNOEESoapClient.EndpointConfiguration.WSUNOEESoap);
            var builder = new ConfigurationBuilder().SetBasePath(Directory.GetCurrentDirectory()).AddJsonFile("appsettings.json");
            Configuration = builder.Build();
        }

        public string SendInformationWS(string xml, string cia)
        {

            try
            {
                string xmlSend;
                var request = new wsSiesa.ImportarXMLRequest();


                xmlSend = "<Importar>";
                xmlSend += $"<NombreConexion>{Configuration.GetSection("SiesaConnection").Value}</NombreConexion>";
                xmlSend += $"<IdCia>{cia}</IdCia>";
                xmlSend += $"<Usuario>{Configuration.GetSection("SiesaUser").Value}</Usuario>";
                xmlSend += $"<Clave>{Configuration.GetSection("SiesaPwd").Value}</Clave>";
                xmlSend += "<Datos>";
                xmlSend += xml;
                xmlSend += "</Datos>";
                xmlSend += "</Importar>";

                request.printTipoError = 0;
                request.pvstrDatos = xmlSend;

                var result = wsSiesa.ImportarXMLAsync(request).Result;

                if (result.printTipoError == 0)
                {
                    return "Importacion Exitosa";
                }
                else
                {
                    return result.ImportarXMLResult.Nodes[1].ToString();
                }


            }
            catch (Exception ex)
            {

                return ex.Message;
            }
        }

        public XElement SendQueryWS(QueryWSSiesa query)
        {
            try
            {
                string xml = "<Consulta>";
                xml += $"<NombreConexion>{Configuration.GetSection("SiesaConnection").Value}</NombreConexion>";
                xml += $"<IdCia>{query.Cia}</IdCia>";
                xml += $"<IdProveedor>{query.Provider}</IdProveedor>";
                xml += $"<IdConsulta>{query.NameQuery}</IdConsulta>";
                xml += $"<Usuario>{Configuration.GetSection("SiesaUser").Value}</Usuario>";
                xml += $"<Clave>{Configuration.GetSection("SiesaPwd").Value}</Clave>";
                xml += "<Parametros>";
                for (int i = 0; i < query.Filters.Count; i++)
                {
                    string[] filters = query.Filters[i].Split(":");
                    xml += $"<{filters[0]}>{filters[1]}</{filters[0]}>";
                }
                xml += "</Parametros>";
                xml += "</Consulta>";

                var result = wsSiesa.EjecutarConsultaXMLAsync(xml).Result;
                return result.Nodes[1];

            }
            catch (System.Exception e)
            {

                throw e;
            }

        }

    }
}
