using Microsoft.Extensions.Configuration;

namespace AnilistConEnie.Bot.Configuration;

public class BotConfiguration
{
    public required ulong GuildId { get; init; }
    public required ulong OwnerId { get; init; }
    public required ChannelConfiguration Channels { get; init; }
    public required RolesConfiguration Roles { get; init; }
    public required EmotesConfiguration Emotes { get; init; }
    public required IReadOnlyList<PaisTimezoneConfiguration> PaisTimezones { get; init; }

    public class ChannelConfiguration
    {
        public required ulong General { get; init; }
        public required ulong ConfigBots { get; init; }
        public required ulong Tsuma { get; init; }
        public required ulong Mudae { get; init; }
        public required ulong ComandosCanal { get; init; }
        public required ulong ComandosForo { get; init; }
        public required ulong Sugerencias { get; init; }
        public required ulong LogChannelInfo { get; init; }
        public required ulong LogChannelError { get; init; }
        public required ulong LogChannelMiembros { get; init; }
        public required ulong Perfiles { get; init; }
        public required ulong Playroom { get; init; }
        public required ulong Moderacion { get; init; }
        public required ulong Colaboradores { get; init; }
        public required ulong Pdd { get; init; }
        public required ulong Bienvenida { get; init; }
        public required ulong Colores { get; init; }
        public required ulong Teiou { get; init; }
        public required ulong Starboard { get; init; }

        /// <summary>Canales cuyos mensajes (y los de sus hilos) no van al starboard.</summary>
        public required IReadOnlyList<ulong> StarboardExcluidos { get; init; }

        public required IntercambiosChannelConfiguration Intercambios { get; init; }

        /// <summary>Canales internos: lo que se escribe ahí no se cita en la despedida.</summary>
        public IReadOnlyList<ulong> SinCita => [Moderacion, ConfigBots, Colaboradores];

        public class IntercambiosChannelConfiguration
        {
            public required ulong Reviews { get; init; }
            public required ulong Anime { get; init; }
            public required ulong Manga { get; init; }
            public required ulong Pelis { get; init; }
            public required ulong Series { get; init; }
            public required ulong Musica { get; init; }
            public required ulong Fanarts { get; init; }
        }
    }

    public class RolesConfiguration
    {
        public required ulong Miembro { get; init; }
        public required ulong Fundador { get; init; }
        public required ulong NoVinculado { get; init; }
        public required ulong Inactivo { get; init; }
        public required ulong ActivoEnComunidad { get; init; }
        public required ulong Invite { get; init; }
        public required ulong Pdd { get; init; }
        public required ulong KamiSama { get; init; }
        public required ulong Colaborador { get; init; }
        public required ulong Cumple { get; init; }
        public required ulong Grinch { get; init; }
        public required ulong GeneroHeHim { get; init; }
        public required ulong GeneroSheHer { get; init; }
        public required ulong GeneroTheyThem { get; init; }
        public required ulong GeneroHeShe { get; init; }
        public required ulong GeneroAnyPronouns { get; init; }
        public required ulong OtrosPais { get; init; }
        public required RangosConfiguration Rangos { get; init; }
        public required IReadOnlyList<ColorRangoConfiguration> ColoresRango { get; init; }

        public class RangosConfiguration
        {
            public required ulong Tama { get; init; }
            public required ulong Casual { get; init; }
            public required ulong Kouhai { get; init; }
            public required ulong Senpai { get; init; }
            public required ulong Hikikomori { get; init; }
            public required ulong Sensei { get; init; }
            public required ulong Ousama { get; init; }
            public required ulong Teiou { get; init; }
        }
    }

    /// <summary>
    /// Emotes del bot (subidos a nivel de aplicación, se resuelven con
    /// <c>DiscordEmojiHelper.GetApplicationEmojiAsync</c>) y del guild (<c>DiscordEmoji.FromGuildEmote</c>).
    /// </summary>
    public class EmotesConfiguration
    {
        public required BotEmotesConfiguration Bot { get; init; }
        public required GuildEmotesConfiguration Guild { get; init; }

        /// <summary>Cada emote tiene un id distinto por aplicación: el de prod y el del bot de test.</summary>
        public class BotEmotesConfiguration
        {
            public required ulong UmaPoints { get; init; }
            public required ulong Worrysad { get; init; }
            public required ulong Worrylove { get; init; }
            public required ulong GatoVanguard { get; init; }
            public required ulong LoreaEste { get; init; }
            public required ulong O7 { get; init; }
        }

        public class GuildEmotesConfiguration
        {
            public required ulong ConfessionReaction { get; init; }
            public required ulong Tenshi { get; init; }
        }
    }

    public record PaisTimezoneConfiguration(ulong RoleId, string Timezone);
    public record ColorRangoConfiguration(ulong RoleId, string Nombre, string Rango, string Categoria);

    public static BotConfiguration FromConfiguration(IConfiguration configuration)
    {
        IConfigurationSection ids = configuration.GetSection("Ids");
        IConfigurationSection channels = ids.GetSection("Channels");
        IConfigurationSection intercambios = channels.GetSection("Intercambios");
        IConfigurationSection roles = ids.GetSection("Roles");
        IConfigurationSection rangos = roles.GetSection("Rangos");
        IConfigurationSection emotesBot = ids.GetSection("Emotes").GetSection("Bot");
        IConfigurationSection emotesGuild = ids.GetSection("Emotes").GetSection("Guild");

        return new BotConfiguration
        {
            GuildId = RequireUlong(ids, "GuildId"),
            OwnerId = RequireUlong(ids, "OwnerId"),
            Channels = new ChannelConfiguration
            {
                General = RequireUlong(channels, "General"),
                ConfigBots = RequireUlong(channels, "ConfigBots"),
                Tsuma = RequireUlong(channels, "Tsuma"),
                Mudae = RequireUlong(channels, "Mudae"),
                ComandosCanal = RequireUlong(channels, "ComandosCanal"),
                ComandosForo = RequireUlong(channels, "ComandosForo"),
                Sugerencias = RequireUlong(channels, "Sugerencias"),
                LogChannelInfo = RequireUlong(channels, "LogChannelInfo"),
                LogChannelError = RequireUlong(channels, "LogChannelError"),
                Perfiles = RequireUlong(channels, "Perfiles"),
                Playroom = RequireUlong(channels, "Playroom"),
                Moderacion = RequireUlong(channels, "Moderacion"),
                Colaboradores = RequireUlong(channels, "Colaboradores"),
                Pdd = RequireUlong(channels, "Pdd"),
                Bienvenida = RequireUlong(channels, "Bienvenida"),
                Colores = RequireUlong(channels, "Colores"),
                Teiou = RequireUlong(channels, "Teiou"),
                LogChannelMiembros = RequireUlong(channels, "LogChannelMiembros"),
                Starboard = RequireUlong(channels, "Starboard"),
                StarboardExcluidos = RequireUlongs(channels, "StarboardExcluidos"),
                Intercambios = new ChannelConfiguration.IntercambiosChannelConfiguration
                {
                    Reviews = RequireUlong(intercambios, "Reviews"),
                    Anime = RequireUlong(intercambios, "Anime"),
                    Manga = RequireUlong(intercambios, "Manga"),
                    Pelis = RequireUlong(intercambios, "Pelis"),
                    Series = RequireUlong(intercambios, "Series"),
                    Musica = RequireUlong(intercambios, "Musica"),
                    Fanarts = RequireUlong(intercambios, "Fanarts"),
                }
            },
            Roles = new RolesConfiguration
            {
                Miembro = RequireUlong(roles, "Miembro"),
                Fundador = RequireUlong(roles, "Fundador"),
                NoVinculado = RequireUlong(roles, "NoVinculado"),
                Inactivo = RequireUlong(roles, "Inactivo"),
                ActivoEnComunidad = RequireUlong(roles, "ActivoEnComunidad"),
                Invite = RequireUlong(roles, "Invite"),
                Pdd = RequireUlong(roles, "Pdd"),
                KamiSama = RequireUlong(roles, "KamiSama"),
                Colaborador = RequireUlong(roles, "Colaborador"),
                Cumple = RequireUlong(roles, "Cumple"),
                Grinch = RequireUlong(roles, "Grinch"),
                GeneroHeHim = RequireUlong(roles, "GeneroHeHim"),
                GeneroSheHer = RequireUlong(roles, "GeneroSheHer"),
                GeneroTheyThem = RequireUlong(roles, "GeneroTheyThem"),
                GeneroHeShe = RequireUlong(roles, "GeneroHeShe"),
                GeneroAnyPronouns = RequireUlong(roles, "GeneroAnyPronouns"),
                OtrosPais = RequireUlong(roles, "OtrosPais"),
                Rangos = new RolesConfiguration.RangosConfiguration
                {
                    Tama = RequireUlong(rangos, "Tama"),
                    Casual = RequireUlong(rangos, "Casual"),
                    Kouhai = RequireUlong(rangos, "Kouhai"),
                    Senpai = RequireUlong(rangos, "Senpai"),
                    Hikikomori = RequireUlong(rangos, "Hikikomori"),
                    Sensei = RequireUlong(rangos, "Sensei"),
                    Ousama = RequireUlong(rangos, "Ousama"),
                    Teiou = RequireUlong(rangos, "Teiou"),
                },
                ColoresRango = RequireColoresRango(roles)
            },
            Emotes = new EmotesConfiguration
            {
                Bot = new EmotesConfiguration.BotEmotesConfiguration
                {
                    UmaPoints = RequireEmoteBot(emotesBot, "UmaPoints"),
                    Worrysad = RequireEmoteBot(emotesBot, "Worrysad"),
                    Worrylove = RequireEmoteBot(emotesBot, "Worrylove"),
                    GatoVanguard = RequireEmoteBot(emotesBot, "GatoVanguard"),
                    LoreaEste = RequireEmoteBot(emotesBot, "LoreaEste"),
                    O7 = RequireEmoteBot(emotesBot, "O7"),
                },
                Guild = new EmotesConfiguration.GuildEmotesConfiguration
                {
                    ConfessionReaction = RequireUlong(emotesGuild, "ConfessionReaction"),
                    Tenshi = RequireUlong(emotesGuild, "Tenshi"),
                }
            },
            PaisTimezones = RequirePaisTimezones(ids)
        };
    }

    private static ulong RequireUlong(IConfigurationSection section, string key)
    {
        string? raw = section[key];
        if (string.IsNullOrEmpty(raw) || !ulong.TryParse(raw, out ulong value) || value == 0)
            throw new InvalidOperationException($"Configuración faltante o inválida en appsettings.json: {section.Path}:{key}");
        return value;
    }

    private static IReadOnlyList<ulong> RequireUlongs(IConfigurationSection section, string key)
    {
        IConfigurationSection lista = section.GetSection(key);
        return [..lista.GetChildren().Select(x => RequireUlong(lista, x.Key))];
    }

    private static ulong RequireEmoteBot(IConfigurationSection emotesBot, string key)
    {
        IConfigurationSection section = emotesBot.GetSection(key);
        return RequireUlong(section, BotEnvironment.EsDebug ? "Test" : "Prod");
    }

    private static IReadOnlyList<ColorRangoConfiguration> RequireColoresRango(IConfigurationSection roles)
    {
        var raw = roles.GetSection("ColoresRango").Get<ColorRangoRaw[]>();
        if (raw is null || raw.Length == 0)
            throw new InvalidOperationException("Configuración faltante o inválida en appsettings.json: Ids:Roles:ColoresRango");
        return raw.Select(r =>
        {
            if (!ulong.TryParse(r.RoleId, out ulong roleId))
                throw new InvalidOperationException($"RoleId inválido en Ids:Roles:ColoresRango: {r.RoleId}");
            if (string.IsNullOrWhiteSpace(r.Categoria))
                throw new InvalidOperationException($"Categoria faltante en Ids:Roles:ColoresRango: {r.Nombre}");
            return new ColorRangoConfiguration(roleId, r.Nombre, r.Rango, r.Categoria);
        }).ToList().AsReadOnly();
    }

    private static IReadOnlyList<PaisTimezoneConfiguration> RequirePaisTimezones(IConfigurationSection ids)
    {
        var raw = ids.GetSection("PaisTimezones").Get<PaisTimezoneRaw[]>();
        if (raw is null || raw.Length == 0)
            throw new InvalidOperationException("Configuración faltante o inválida en appsettings.json: Ids:PaisTimezones");
        return raw.Select(r =>
        {
            if (!ulong.TryParse(r.RoleId, out ulong roleId))
                throw new InvalidOperationException($"RoleId inválido en Ids:PaisTimezones: {r.RoleId}");
            return new PaisTimezoneConfiguration(roleId, r.Timezone);
        }).ToList().AsReadOnly();
    }

    private record ColorRangoRaw(string RoleId, string Nombre, string Rango, string Categoria);
    private record PaisTimezoneRaw(string RoleId, string Timezone);
}
