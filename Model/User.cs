namespace SkyApi.Models
{
    public class User
    {
        public string idUsuario { get; set; }
        public string usuario { get; set; }
        public string password { get; set; }
        public string rol { get; set; }

        public static List<User> DB()
        {
            var list = new List<User>()
            {
                new User
                {
                    idUsuario = "1",
                    usuario = "rey",
                    password = "123.",
                    rol = "administrador"
                },
                new User
                {
                    idUsuario = "2",
                    usuario = "Marcos",
                    password = "123.",
                    rol = "empleado"
                },
                new User
                {
                    idUsuario = "3",
                    usuario = "Lucas",
                    password = "123.",
                    rol = "asesor"
                },
                new User
                {
                    idUsuario = "4",
                    usuario = "Juan",
                    password = "123.",
                    rol = "administrador"
                }
            };

            return list;
        }
    }
}
