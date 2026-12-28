# ¿Para qué sirve esta carpeta?

Acá guardamos scripts auxiliares para preparar el entorno de desarrollo, no código que se ejecute cada vez que abrimos EOP.

`permitir-mi-ip.ps1` anota tu IP actual en el firewall de los archivos y de la base de Azure. Se corre cuando desde tu PC dejan de funcionar porque la IP cambió; las instrucciones están al principio del archivo.

Además está `inicializar-administrador.sql`. Sirve para registrar el primer administrador en una base local de desarrollo, cuando todavía no tenemos uno activo que pueda crear otros usuarios. Antes de ejecutarlo, hay que completar los datos del usuario y comprobar que su cuenta exista en Microsoft Entra ID.

Es exclusivo para desarrollo local. No ejecutarlo en la base real de Azure ni guardar datos personales o credenciales en el repositorio.
