using EOP.Gestion.Core.ServiciosDominio.Clientes;

namespace EOP.Gestion.WebApp.Servicios
{
    public class DatosFiscalesEop
    {
        private readonly IConfiguration _configuration;

        public DatosFiscalesEop(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string? ObtenerRutNormalizado()
        {
            string? rut = _configuration["Facturacion:RutEop"];

            if (!ValidadorRut.EsValido(rut))
            {
                return null;
            }

            return ValidadorRut.Normalizar(rut);
        }
    }
}

