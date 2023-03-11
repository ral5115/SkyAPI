
using SkyApi.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace SkyApi.Service.Contracts
{
    public interface IWSSiesaService
    {
        public string SendInformationWS(string xml, string cia);
        public XElement SendQueryWS(QueryWSSiesa query);
    }
}
