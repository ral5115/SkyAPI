namespace SkyApi.Models
{
    public class User
    {
        public string idUsuario { get; set; }
        public string usuario { get; set; }
        public string passrowd { get; set; }
        public string rol { get; set; }

        public static List<User> DB()
        {
            var list = new List<User>()
            {
                new User
                {
                    idUsuario = "1",
                    usuario = "rey",
                    passrowd = "123.",
                    rol = "administrador"
                },
                new User
                {
                    idUsuario = "2",
                    usuario = "Marcos",
                    passrowd = "123.",
                    rol = "empleado"
                },
                new User
                {
                    idUsuario = "3",
                    usuario = "Lucas",
                    passrowd = "123.",
                    rol = "asesor"
                },
                new User
                {
                    idUsuario = "4",
                    usuario = "Juan",
                    passrowd = "123.",
                    rol = "administrador"
                }
            };

            return list;
        }
    }
}
