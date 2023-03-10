using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using SkyApi.Models;
using Newtonsoft.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using SkyApi.Service.Contracts;

namespace SkyApi.Controllers
{
    [ApiController]
    [Route("usuario")]
    public class UserController : ControllerBase
    {
        public IJWTService _jwtService;
        public UserController(IJWTService jwtService)
        {
            _jwtService = jwtService;
        }

        [HttpPost]
        [Route("login")]
        public dynamic Login(User user)
        {
           return _jwtService.TokenGeneration(user);            
        }
    }
}
