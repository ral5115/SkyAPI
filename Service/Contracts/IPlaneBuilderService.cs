using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SkyApi.Service.Contracts
{
    public interface IPlaneBuilderService
    {
        public string BuildInitial(DataSet structure, JObject json);
        public string BuildMasters(DataSet structure, JObject json, ref int consectLine);
        public string BuildDetails(DataSet structure, JObject json, ref int consectLine);
        public string BuildFinal(DataSet structure, JObject json, ref int consectLine);
        public string BuildPlane(List<JObject> value, DataSet structure);

        public void GeneratePlane(string plane);
    }
}
