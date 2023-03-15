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
        private IIntegrationService _integrationService;
        private IWSSiesaService _wsSiesaService;

        public SiesaController(IIntegrationService integrationService, IWSSiesaService wsSiesaService)
        {
            _integrationService = integrationService;
            _wsSiesaService = wsSiesaService;   
        }

        // POST api/values
        [HttpPost]
        //[Authorize]
        public string Post([FromBody] List<JObject> value)
        {
            if (value == null)
            {
                return "invalid request: no playload";
            }
            
            return _integrationService.ExecuteIntegration(value);
        }

        [Route("Query")]
        [HttpPost]
        [Authorize]
        public IActionResult Post([FromBody] QueryWSSiesa value)
        {
            try
            {
                _wsSiesaService = new WSSiesaService();
                return Ok(_wsSiesaService.SendQueryWS(value));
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
