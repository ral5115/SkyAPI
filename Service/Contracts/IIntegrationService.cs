using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SkyApi.Service.Contracts
{
    public interface IIntegrationService
    {
        Task<string> ExecuteIntegration(List<JObject> value);
        string SendXml(string xml);
        bool IsSuccessfulResponse(string? response);
    }
}
