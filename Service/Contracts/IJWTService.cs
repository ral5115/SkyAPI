using Newtonsoft.Json.Linq;
using SkyApi.Models;
using System.Security.Claims;

namespace SkyApi.Service.Contracts
{
    public interface IJWTService
    {
        public dynamic TokenGeneration(User user);
        public dynamic VerifyToken(ClaimsIdentity identity);
    }
}
