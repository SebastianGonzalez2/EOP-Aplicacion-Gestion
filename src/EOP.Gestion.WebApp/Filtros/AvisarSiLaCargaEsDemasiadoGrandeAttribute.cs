using EOP.Gestion.Core.ServiciosDominio.Documentos;
using EOP.Gestion.WebApp.ViewModels.Proyectos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace EOP.Gestion.WebApp.Filtros
{
    // US-033 (RF-59): si el envío es tan grande que el servidor no lo va a leer, volvemos a la
    // pestaña Documentos con un mensaje claro. Sin esto, el usuario vería un error 400 en blanco.
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class AvisarSiLaCargaEsDemasiadoGrandeAttribute : Attribute, IAuthorizationFilter, IOrderedFilter
    {
        // Además del archivo, el envío trae el tipo elegido, el token y los separadores del
        // formulario. Ese margen también deja que un archivo apenas pasado de 100 MB llegue
        // a la acción y reciba el error al lado del campo.
        public const long TamanioMaximoDelEnvio = ValidadorArchivoDocumento.TamanioMaximoEnBytes + 1024 * 1024;

        // Tiene que correr antes del control del token antifalsificación (orden 1000), que es
        // el primero en leer el contenido del envío.
        public int Order => 800;

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            long? tamanioDelEnvio = context.HttpContext.Request.ContentLength;

            if (tamanioDelEnvio == null || tamanioDelEnvio <= TamanioMaximoDelEnvio)
            {
                return;
            }

            ITempDataDictionaryFactory fabricaTempData =
                context.HttpContext.RequestServices.GetRequiredService<ITempDataDictionaryFactory>();

            ITempDataDictionary tempData = fabricaTempData.GetTempData(context.HttpContext);
            tempData["MensajeError"] = ValidadorArchivoDocumento.MensajeTamanioExcedido;
            // Como cortamos el pedido antes de la acción, lo tenemos que guardar nosotros.
            tempData.Save();

            context.Result = new RedirectToActionResult(
                "Detalle",
                "Proyectos",
                new { id = context.RouteData.Values["id"], seccion = SeccionFichaProyecto.Documentos });
        }
    }
}
