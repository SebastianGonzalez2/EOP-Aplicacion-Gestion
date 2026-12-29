using EOP.Gestion.Core.Entidades.Usuarios;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace EOP.Gestion.Tests.EndToEnd;

// S6-T02 (US-004, RF-07): grabación de audio del relevamiento en un navegador real.
public partial class GuardadoYEdicionNavegadorTests
{
    [FactEnNavegador]
    public async Task GrabacionAudio_IniciaDetienePreparaBloqueaNuevaYPermiteQuitar()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await InstalarSimuladorGrabacionAudioAsync(pagina, """
            {
                formatosSoportados: ["audio/webm;codecs=opus", "audio/webm"],
                mimeGrabador: "audio/webm;codecs=opus",
                bytesPorFragmento: 4096
            }
        """);

        await AbrirPresupuestoAsync(pagina, _primero);

        ILocator botonGrabar = pagina.Locator("#boton-grabar-audio");
        ILocator contenedor = pagina.Locator("#grabador-audio-relevamiento");
        ILocator bloqueActivo = contenedor.Locator("[data-grabador-activo]");
        ILocator bloquePreparado = contenedor.Locator("[data-grabador-preparado]");

        await Expect(botonGrabar).ToBeVisibleAsync();
        await Expect(botonGrabar).ToBeEnabledAsync();
        await Expect(contenedor).ToBeHiddenAsync();

        // Iniciar grabación: muestra estado activo y bloquea iniciar una segunda grabación.
        await botonGrabar.ClickAsync();
        await Expect(bloqueActivo).ToBeVisibleAsync();
        await Expect(bloqueActivo.GetByText("Grabando audio")).ToBeVisibleAsync();
        await Expect(botonGrabar).ToBeDisabledAsync();
        await Expect(contenedor).ToHaveAttributeAsync("data-estado-audio", "grabando");

        // Detener grabación: libera el micrófono y deja el audio visible como pendiente.
        await bloqueActivo.GetByRole(AriaRole.Button, new() { Name = "Detener grabación" }).ClickAsync();
        await Expect(bloquePreparado).ToBeVisibleAsync();
        await Expect(bloquePreparado.GetByText("Pendiente de transcripción", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(bloquePreparado.Locator("[data-grabador-formato]")).ToHaveTextAsync("WEBM");
        await Expect(bloquePreparado.Locator("[data-grabador-nombre]")).ToContainTextAsync(".webm");
        await Expect(contenedor).ToHaveAttributeAsync("data-estado-audio", "pendiente");
        await Expect(botonGrabar).ToBeDisabledAsync();

        int pistasDetenidas = await pagina.EvaluateAsync<int>("() => window.__estadoAudioSimulado.pistasDetenidas");
        Assert.Equal(1, pistasDetenidas);

        string? srcAudio = await bloquePreparado.Locator("[data-grabador-reproductor]").GetAttributeAsync("src");
        Assert.NotNull(srcAudio);
        Assert.StartsWith("blob:", srcAudio);

        bool audioDisponibleEnContrato = await pagina.EvaluateAsync<bool>(
            "() => Boolean(window.eopGrabadorAudioRelevamiento?.tieneAudioPendiente() && window.eopGrabadorAudioRelevamiento.obtenerAudioPreparado()?.extension === 'webm')");
        Assert.True(audioDisponibleEnContrato);

        // Quitar audio pendiente vuelve a habilitar la grabación.
        await bloquePreparado.GetByRole(AriaRole.Button, new() { Name = "Quitar audio" }).ClickAsync();
        await Expect(bloquePreparado).ToBeHiddenAsync();
        await Expect(contenedor).ToBeHiddenAsync();
        await Expect(botonGrabar).ToBeEnabledAsync();
        await Expect(contenedor).ToHaveAttributeAsync("data-estado-audio", "inactivo");
        Assert.Empty(App.ErroresDeScript);
    }

    [FactEnNavegador]
    public async Task GrabacionAudio_CancelarLiberaElMicrofonoSinDejarAudioPendiente()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await InstalarSimuladorGrabacionAudioAsync(pagina, """
            {
                formatosSoportados: ["audio/webm"],
                mimeGrabador: "audio/webm",
                bytesPorFragmento: 2048
            }
        """);

        await AbrirPresupuestoAsync(pagina, _primero);

        ILocator botonGrabar = pagina.Locator("#boton-grabar-audio");
        ILocator contenedor = pagina.Locator("#grabador-audio-relevamiento");
        ILocator bloqueActivo = contenedor.Locator("[data-grabador-activo]");

        await botonGrabar.ClickAsync();
        await Expect(bloqueActivo).ToBeVisibleAsync();

        await bloqueActivo.GetByRole(AriaRole.Button, new() { Name = "Cancelar" }).ClickAsync();
        await Expect(bloqueActivo).ToBeHiddenAsync();
        await Expect(contenedor).ToBeHiddenAsync();
        await Expect(botonGrabar).ToBeEnabledAsync();

        int pistasDetenidas = await pagina.EvaluateAsync<int>("() => window.__estadoAudioSimulado.pistasDetenidas");
        Assert.Equal(1, pistasDetenidas);
        Assert.False(await pagina.EvaluateAsync<bool>("() => window.eopGrabadorAudioRelevamiento.tieneAudioPendiente()"));
        Assert.Empty(App.ErroresDeScript);
    }

    [FactEnNavegador]
    public async Task GrabacionAudio_EnSafariMovilUsaAudioMp4ConExtensionM4a()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await pagina.SetViewportSizeAsync(375, 812);
        await InstalarSimuladorGrabacionAudioAsync(pagina, """
            {
                formatosSoportados: ["audio/mp4"],
                mimeGrabador: "audio/mp4",
                bytesPorFragmento: 3072
            }
        """);

        await AbrirPresupuestoAsync(pagina, _primero);
        await AssertSinDesplazamientoHorizontalAsync(pagina);

        ILocator contenedor = pagina.Locator("#grabador-audio-relevamiento");
        await pagina.Locator("#boton-grabar-audio").ClickAsync();
        await Expect(contenedor.Locator("[data-grabador-activo]")).ToBeVisibleAsync();
        await AssertSinDesplazamientoHorizontalAsync(pagina);

        await contenedor.GetByRole(AriaRole.Button, new() { Name = "Detener grabación" }).ClickAsync();
        await Expect(contenedor.Locator("[data-grabador-preparado]")).ToBeVisibleAsync();
        await Expect(contenedor.Locator("[data-grabador-formato]")).ToHaveTextAsync("M4A");
        await Expect(contenedor.Locator("[data-grabador-nombre]")).ToContainTextAsync(".m4a");
        await AssertSinDesplazamientoHorizontalAsync(pagina);

        // Limpiamos antes de cerrar para no disparar beforeunload.
        await contenedor.GetByRole(AriaRole.Button, new() { Name = "Quitar audio" }).ClickAsync();
        Assert.Empty(App.ErroresDeScript);
    }

    [FactEnNavegador]
    public async Task GrabacionAudio_PermisoDenegadoInformaElErrorYPermiteSeguirUsandoTexto()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await InstalarSimuladorGrabacionAudioAsync(pagina, """
            {
                errorGetUserMedia: "NotAllowedError"
            }
        """);

        await AbrirPresupuestoAsync(pagina, _primero);

        ILocator contenedor = pagina.Locator("#grabador-audio-relevamiento");
        ILocator mensaje = contenedor.Locator("[data-grabador-mensaje]");

        await pagina.Locator("#boton-grabar-audio").ClickAsync();
        await Expect(mensaje).ToBeVisibleAsync();
        await Expect(mensaje).ToContainTextAsync("No se otorgó permiso para usar el micrófono.");
        await Expect(pagina.Locator("#boton-grabar-audio")).ToBeEnabledAsync();

        // RNF-13: el relevamiento escrito sigue funcionando con normalidad.
        await pagina.GetByRole(AriaRole.Button, new() { Name = "Editar relevamiento" }).ClickAsync();
        ILocator dialogo = pagina.Locator("#modalRelevamiento");
        await dialogo.GetByLabel("Observaciones del relevamiento").FillAsync("Observación escrita tras permiso denegado.");
        await dialogo.GetByRole(AriaRole.Button, new() { Name = "Aplicar cambios" }).ClickAsync();

        ILocator regionTexto = pagina.GetByRole(AriaRole.Region, new() { Name = "Observaciones del relevamiento" });
        await Expect(regionTexto).ToHaveTextAsync("Observación escrita tras permiso denegado.");
        Assert.Empty(App.ErroresDeScript);
    }

    [FactEnNavegador]
    public async Task GrabacionAudio_SinSoporteDelNavegadorOFueraDeFormatosRf07_InformaConClaridad()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await pagina.AddInitScriptAsync("""
            window.MediaRecorder = undefined;
        """);

        await AbrirPresupuestoAsync(pagina, _primero);

        ILocator mensaje = pagina.Locator("#grabador-audio-relevamiento [data-grabador-mensaje]");
        await pagina.Locator("#boton-grabar-audio").ClickAsync();
        await Expect(mensaje).ToBeVisibleAsync();
        await Expect(mensaje).ToContainTextAsync("no admite la grabación directa de audio");

        // Segunda prueba en nueva página: navegador cuyo MediaRecorder solo graba audio/ogg (fuera de RF-07).
        var (_, paginaOgg) = await EntrarComoAsync(RolUsuario.Operador);
        await InstalarSimuladorGrabacionAudioAsync(paginaOgg, """
            {
                formatosSoportados: [],
                mimeGrabador: "audio/ogg"
            }
        """);

        await AbrirPresupuestoAsync(paginaOgg, _primero);
        await paginaOgg.Locator("#boton-grabar-audio").ClickAsync();
        ILocator mensajeOgg = paginaOgg.Locator("#grabador-audio-relevamiento [data-grabador-mensaje]");
        await Expect(mensajeOgg).ToBeVisibleAsync();
        await Expect(mensajeOgg).ToContainTextAsync("MP3, M4A, WAV y WEBM");

        int pistasDetenidas = await paginaOgg.EvaluateAsync<int>("() => window.__estadoAudioSimulado.pistasDetenidas");
        Assert.Equal(1, pistasDetenidas);
        Assert.Empty(App.ErroresDeScript);
    }

    [FactEnNavegador]
    public async Task GrabacionAudio_AlAlcanzarElLimiteTecnicoSeDetieneAutomaticamenteConAviso()
    {
        // 26.000.000 bytes (~24,8 MB) supera el umbral preventivo (25 MB - 256 KB) pero queda
        // dentro del límite técnico de 25 MB (26.214.400 bytes), así se detiene sola y conserva el audio.
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await InstalarSimuladorGrabacionAudioAsync(pagina, """
            {
                formatosSoportados: ["audio/webm"],
                mimeGrabador: "audio/webm",
                emitirFragmentoInmediatoBytes: 26000000
            }
        """);

        await AbrirPresupuestoAsync(pagina, _primero);
        ILocator contenedor = pagina.Locator("#grabador-audio-relevamiento");

        await pagina.Locator("#boton-grabar-audio").ClickAsync();
        await Expect(contenedor.Locator("[data-grabador-preparado]")).ToBeVisibleAsync();
        await Expect(contenedor.Locator("[data-grabador-mensaje]")).ToBeVisibleAsync();
        await Expect(contenedor.Locator("[data-grabador-mensaje]")).ToContainTextAsync("límite técnico de 25 MB");
        Assert.True(await pagina.EvaluateAsync<bool>(
            "() => window.eopGrabadorAudioRelevamiento.obtenerAudioPreparado()?.detenidaPorLimite === true"));

        await contenedor.GetByRole(AriaRole.Button, new() { Name = "Quitar audio" }).ClickAsync();
        Assert.Empty(App.ErroresDeScript);
    }

    [FactEnNavegador]
    public async Task GrabacionAudio_SiSeDesconectaElMicrofonoConservaLoGrabadoConAdvertencia()
    {
        var (_, pagina) = await EntrarComoAsync(RolUsuario.Operador);
        await InstalarSimuladorGrabacionAudioAsync(pagina, """
            {
                formatosSoportados: ["audio/webm"],
                mimeGrabador: "audio/webm",
                bytesPorFragmento: 2048
            }
        """);

        await AbrirPresupuestoAsync(pagina, _primero);
        ILocator contenedor = pagina.Locator("#grabador-audio-relevamiento");

        await pagina.Locator("#boton-grabar-audio").ClickAsync();
        await Expect(contenedor.Locator("[data-grabador-activo]")).ToBeVisibleAsync();

        // Simulamos la desconexión del micrófono (p. ej., llamada entrante o auricular desconectado).
        await pagina.EvaluateAsync("() => window.__estadoAudioSimulado.simularDesconexionMicrofono()");

        await Expect(contenedor.Locator("[data-grabador-preparado]")).ToBeVisibleAsync();
        await Expect(contenedor.Locator("[data-grabador-mensaje]")).ToBeVisibleAsync();
        await Expect(contenedor.Locator("[data-grabador-mensaje]")).ToContainTextAsync("El micrófono se desconectó durante la grabación.");

        await contenedor.GetByRole(AriaRole.Button, new() { Name = "Quitar audio" }).ClickAsync();
        Assert.Empty(App.ErroresDeScript);
    }

    private static Task InstalarSimuladorGrabacionAudioAsync(IPage pagina, string configuracionJson)
    {
        return pagina.AddInitScriptAsync($$"""
            (() => {
                const config = {{configuracionJson}};
                const listenersPista = [];
                const estado = {
                    pistasDetenidas: 0,
                    simularDesconexionMicrofono: () => {
                        for (const fn of listenersPista) {
                            fn();
                        }
                    }
                };
                window.__estadoAudioSimulado = estado;

                const mediaDevicesSimulado = {
                    getUserMedia: async () => {
                        if (config.errorGetUserMedia) {
                            throw new DOMException("Error simulado", config.errorGetUserMedia);
                        }

                        const pista = {
                            kind: "audio",
                            readyState: "live",
                            stop: () => {
                                if (pista.readyState !== "ended") {
                                    pista.readyState = "ended";
                                    estado.pistasDetenidas += 1;
                                }
                            },
                            addEventListener: (tipo, fn) => {
                                if (tipo === "ended") {
                                    listenersPista.push(fn);
                                }
                            }
                        };

                        return {
                            getTracks: () => [pista],
                            getAudioTracks: () => [pista]
                        };
                    }
                };

                Object.defineProperty(navigator, "mediaDevices", {
                    configurable: true,
                    value: mediaDevicesSimulado
                });

                class MediaRecorderSimulado {
                    constructor(stream, options) {
                        this.stream = stream;
                        this.mimeType = (options && options.mimeType) || config.mimeGrabador || "audio/webm";
                        this.state = "inactive";
                        this._listeners = {};
                    }

                    static isTypeSupported(mime) {
                        const lista = config.formatosSoportados || [];
                        return lista.includes(mime);
                    }

                    addEventListener(tipo, fn) {
                        if (!this._listeners[tipo]) {
                            this._listeners[tipo] = [];
                        }
                        this._listeners[tipo].push(fn);
                    }

                    _emitir(tipo, evento) {
                        const lista = this._listeners[tipo] || [];
                        for (const fn of lista) {
                            fn(evento);
                        }
                    }

                    start() {
                        this.state = "recording";
                        if (config.emitirFragmentoInmediatoBytes) {
                            window.setTimeout(() => {
                                if (this.state === "recording") {
                                    const datos = new Uint8Array(config.emitirFragmentoInmediatoBytes);
                                    this._emitir("dataavailable", {
                                        data: new Blob([datos], { type: this.mimeType })
                                    });
                                }
                            }, 20);
                        }
                    }

                    stop() {
                        if (this.state === "inactive") {
                            return;
                        }
                        this.state = "inactive";
                        window.setTimeout(() => {
                            if (!config.emitirFragmentoInmediatoBytes) {
                                const bytes = config.bytesPorFragmento || 1024;
                                const datos = new Uint8Array(bytes);
                                this._emitir("dataavailable", {
                                    data: new Blob([datos], { type: this.mimeType })
                                });
                            }
                            this._emitir("stop", {});
                        }, 20);
                    }
                }

                window.MediaRecorder = MediaRecorderSimulado;
            })();
        """);
    }
}
