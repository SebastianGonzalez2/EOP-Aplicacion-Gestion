namespace EOP.Gestion.WebApp
{
    // Arma las iniciales que van dentro de los círculos (avatares) de la interfaz.
    // Está acá para que la barra de arriba y los listados usen la misma regla.
    public static class InicialesDeNombre
    {
        // Las iniciales son la primera letra de las dos primeras palabras del nombre.
        public static string Obtener(string nombre)
        {
            string[] palabrasDelNombre = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string iniciales = "";

            for (int i = 0; i < palabrasDelNombre.Length && i < 2; i++)
            {
                iniciales += char.ToUpperInvariant(palabrasDelNombre[i][0]);
            }

            return iniciales;
        }
    }
}
