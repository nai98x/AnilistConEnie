<p align="center"><img src="https://i.imgur.com/Rgt68L2.png" width="200px" height="200px"></p>
<p align="center">
  Bot multipropósito para el servidor de Discord Añilist, desarrollado en DSharpPlus sobre .NET 10.
  <br><br>
  <a href="https://www.codefactor.io/repository/github/nai98x/anilistconenie" target="_blank"><img src="https://www.codefactor.io/repository/github/nai98x/anilistconenie/badge" alt="Codefactor"></a>
  <a href="https://github.com/nai98x/anilistconenie/actions/workflows/deploy.yml" target="_blank"><img src="https://github.com/nai98x/anilistconenie/actions/workflows/deploy.yml/badge.svg?branch=master" alt="CI/CD"></a>
  <a><img src="https://img.shields.io/github/languages/code-size/nai98x/anilistconenie?style=?style=plastic&color=blueviolet" alt="Code size"></a>
  <br><br>
  <a href="https://discord.gg/W3Ds9jbeGA" target="_blank"><img src="https://discord.com/api/guilds/862408834693070898/embed.png?style=banner2" alt="Yumiko support server"></a>
</p>

---

## Stack

- **.NET 10** — lenguaje de programación para toda la solución.
- **DSharpPlus** — librería de Discord (se usan paquetes *nightly/preview*).
- **Base de datos relacional (Dapper)** — *database-first* y accedida vía stored procedures.
- **Firebase** — Uso en Storage (imágenes de `/subirimagen`).
- **AniList GraphQL API** — datos de animes, mangas y perfiles.
- **ScottPlot / SkiaSharp** — generación de charts.
- **Serilog** — logging a consola y archivo.

## Arquitectura

La solución (`AnilistConEnie.sln`) sigue una arquitectura limpia con 4 proyectos en `src/`. La
dirección de dependencias es **Domain ← Application ← Infrastructure ← Bot**: cada capa solo conoce a
las de adentro.

| Proyecto | Responsabilidad |
|----------|-----------------|
| **AnilistConEnie.Domain** | Entidades, enums, excepciones e interfaces. Define los contratos (`Interfaces/IAnilistClient.cs`, `Interfaces/Repositories/*`) que implementa Infrastructure. Sin dependencias hacia las otras capas. |
| **AnilistConEnie.Application** | Lógica de negocio, mayormente como clases estáticas sin estado: `Xp/`, `Actividad/`, `Moderation/`, `Confessions/`, `Challenges/`, `Membership/`, `Charts/`, `Anilist/`, `Backups/`, `Fun/`, `Premios/`, `Triggers/`, `Helpers/`. No depende de Discord ni de la infraestructura. |
| **AnilistConEnie.Infrastructure** | Acceso a datos y servicios externos: `Database/DbConnectionFactory.cs` + `Repositories/*` (Dapper, stored procedures), `Firebase/FirebaseService.cs` + `Repositories/FirebaseRepository.cs` (Storage), `Anilist/` (cliente GraphQL: `AnilistClient`, `AnilistGraphQLExecutor`, `AnilistQueries`) y `Charts/`. |
| **AnilistConEnie.Bot** | Punto de entrada y todo lo relacionado a Discord: comandos, handlers de eventos, tareas programadas, estado en memoria, configuración y configuración de inyección de dependencias. |

**Decisiones de diseño:**

- El **estado en memoria** del bot usa cache en singletons separados por responsabilidad (`Bot/Services/State/*`).
- La **lógica de negocio** se mantiene en Application, preferentemente como funciones estáticas
  (reciben sus datos por parámetro), de modo que el Bot solo orquesta. Lo que necesita dependencias
  va como servicio de instancia (`AnilistServerScoreService`, `XpChartService`).
- El acceso a **AniList** está centralizado en un único cliente (`Infrastructure/Anilist/`) con
  reintentos (Polly) y rate limit, detrás de la interfaz `IAnilistClient`.

## Mapa del código

| Qué | Dónde |
|-----|-------|
| **Entry point / arranque** | `Bot/Program.cs` — configura Serilog, construye el `Host` y registra todo el DI. |
| **Cableado de Discord** | `Bot/Extensions/ServiceCollectionExtensions.cs` — cliente de Discord, interactivity, comandos y lectura del token. |
| **Servicios del Bot en DI** | `Bot/Extensions/BotServiceExtensions.cs` — estado, helpers y hosted services. |
| **Servicios por capa en DI** | `Application/Extensions/ApplicationServiceExtensions.cs`, `Infrastructure/Extensions/InfrastructureServiceExtensions.cs`. |
| **Configuración** | `Bot/Configuration/BotConfiguration.cs` (IDs de Discord) y `Bot/Configuration/BehaviorSettings.cs` (parámetros configurables). |
| **Slash commands** | `Bot/Commands/Slash/*.cs` — `Admin`, `Anilist`, `Challenges`, `Fun`, `Owner`, `Premios`, `Teiou`, `Triggers`, `Usuarios`, `Xp`. Se autoregistran vía `AddDiscoveredSlashCommands` (`Bot/Extensions/CommandsExtensionExtensions.cs`). |
| **Otros comandos** | `Bot/Commands/Text/` y `Bot/Commands/ContextMenu/`, con sus propios `AddDiscovered*`. |
| **Infra de comandos** | `Bot/Commands/Framework/` — `Checks/`, `Attributes/`, `Choices/`, `AutoComplete/` y `CommandErrorHandler.cs`. |
| **Handlers de eventos** | `Bot/Events/Handlers/*` (`Message*`, `GuildMember*`, `GuildAuditLogCreated`, `ComponentInteraction`, `MessageReactionAdded`, `Session*`, `GuildDownloadCompleted`, `Zombied`). Se registran y configuran en `Bot/Events/EventHandlerRegistrar.cs` (resolución diferida vía `ServiceProvider` para evitar el ciclo de dependencias en el arranque). |
| **Tareas programadas** | `Bot/Services/Scheduling/CronBackgroundService.cs` y `Tasks/*` (`Minute`, `Hourly`, `Daily`, `Backup`), como hosted services. |
| **Estado en memoria** | `Bot/Services/State/*` (`XpState`, `TriggersState`, `ConfessionsState`, `HackedAccountState`, etc.). |
| **Helpers / servicios del Bot** | `Bot/Helpers/*` (`AnilistService`, `GuildMaintenanceService`, `DiscordLogService`, `RangoRoles`, `DiscordInteractivity`, …). |
| **Servicio principal** | `Bot/Services/DiscordBotService.cs` — hosted service que conecta y mantiene el cliente. |

## Configuración

### `appsettings.json`

En `src/AnilistConEnie.Bot/appsettings.json`. Tiene dos bloques:

- **`Ids`** — IDs del servidor, canales, roles, emotes y timezones. Se bindean en `BotConfiguration.cs`.
- **Reglas de negocio configurables** — secciones `AntiSpam`, `LimpiezaMiembros`, `Cooldowns`, `Xp`,
  `MensajesDiarios`, `Confesiones`, `SubirImagen`, `Traduccion` y `Logs`. Se bindean en `BehaviorSettings.cs` (cada sección tiene
  sus defaults).

### Token de Discord

Se provee por fuera mediante la clave **`discordToken`**: variable de entorno o User
Secrets con la misma clave. Si falta o es inválido, el bot falla al iniciar.

### Credenciales de Firebase

Un archivo JSON de cuenta de servicio con este nombre exacto (el que carga
`Infrastructure/Firebase/FirebaseService.cs`):

- `firebase-anilistconenie.json` — solo para **Storage** (subida de imágenes de `/subirimagen`).

La carpeta que lo contiene se indica por fuera con la clave **`FIREBASE_CREDENTIALS_DIR`**.

### Base de datos

Persistencia principal. Acceso vía **Dapper**, centralizado en
`Infrastructure/Database/DbConnectionFactory.cs`. Es
*database-first* y se accede **solo vía stored procedures**; el esquema y los procedimientos están
dentro de la carpeta `db/`. La connection string se provee por fuera con la clave
**`ConnectionStrings:Database`**: variable de entorno o User Secrets. Detalle
de setup en `deploy/README.md`.

El bot además espeja el vínculo de AniList en la base de **Yumiko** (otra base, con su propio rol),
cuya connection string va en **`ConnectionStrings:Yumiko`** (ver `db/README.md`).

### Backups

En release, el bot avisa si no se detecta el backup diario de la base. La ruta del archivo de estado que
deja el backup se provee por fuera con la clave **`Backups:RutaEstado`** (variable de entorno
`Backups__RutaEstado`); en debug no se exige.

## Requisitos y ejecución

- .NET 10 SDK.
- Restaurar paquetes (algunos de DSharpPlus son *preview*, hay que permitir versiones preliminares):

```bash
dotnet restore
```

- Ejecutar el bot:

```bash
dotnet run --project src/AnilistConEnie.Bot
```

## Tests

`tests/AnilistConEnie.Application.Tests` (xUnit) cubre la lógica de negocio de Application con tests
unitarios puros: un archivo por clase y métodos nombrados `Metodo_Escenario_Resultado`. Infrastructure
y Bot no tienen tests (dependen de Discord, la base de datos o el render de imágenes).

```bash
dotnet test
```
