using AnilistConEnie.Application.Fun;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Exceptions;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Commands.Framework.AutoComplete;

public class ImagenesUsuarioAutoCompleteProvider : IAutoCompleteProvider
{
    // Discord descarta las opciones que llegan después de 3 segundos.
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(2.5);

    public async ValueTask<IEnumerable<DiscordAutoCompleteChoice>> AutoCompleteAsync(AutoCompleteContext context)
    {
        ImagenesUsuarioService service = context.ServiceProvider.GetRequiredService<ImagenesUsuarioService>();

        IReadOnlyList<ImagenGuardada> imagenes;
        try
        {
            using CancellationTokenSource cts = new(EsperaMaxima);
            imagenes = await service.ListarAsync(context.User.Id, cts.Token);
        }
        catch (Exception ex) when (ex is ImagenesStorageException or OperationCanceledException)
        {
            return [];
        }

        string valor = context.UserInput?.ToString() ?? string.Empty;

        return imagenes
            .Select(x => (x.Clave, Descripcion: Describir(x)))
            .Where(x => x.Descripcion.Contains(valor, StringComparison.OrdinalIgnoreCase))
            .Take(25)
            .Select(x => new DiscordAutoCompleteChoice(x.Descripcion, x.Clave));
    }

    private static string Describir(ImagenGuardada imagen)
    {
        string nombre = ImagenUsuarioClave.NombreArchivo(imagen.Clave);
        return imagen.SubidaEl is { } fecha
            ? $"{RelojServidor.EnHoraLocal(fecha.UtcDateTime):dd/MM/yyyy HH:mm} · {nombre}"
            : nombre;
    }
}
