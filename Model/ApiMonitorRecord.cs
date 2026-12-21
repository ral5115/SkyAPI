namespace SkyApi.Model
{
    public class ApiMonitorRecord
    {
        public long Id { get; set; }
        public string? IdTransaction { get; set; }
        public string PayloadJson { get; set; } = string.Empty;
        public string? XmlEnviado { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
        public string ErrorDetalle { get; set; } = string.Empty;
        public int Intentos { get; set; } = 1;
        public DateTime FechaCreacion { get; set; }
        public DateTime UltimoIntento { get; set; }
        public DateTime ProximoIntento { get; set; }
    }
}
