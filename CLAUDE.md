# CLAUDE.md

Guía para trabajar en este repo: arquitectura y **convenciones** a respetar al editar.

## Regla absoluta: nunca commitear ni pushear

**NUNCA** ejecutes `git commit`, `git push` ni ninguna operación que escriba en el historial o el
remoto. Los commits y pushes los hace **exclusivamente el dueño del repo, a mano**. Podés editar
archivos, correr builds/tests y preparar cambios, pero el versionado lo controla siempre la persona.

## Regla absoluta: cero warnings de compilación

`Directory.Build.props` en la raíz activa `TreatWarningsAsErrors` (y `MSBuildTreatWarningsAsErrors`)
para **todos** los proyectos: cualquier warning **rompe el build**, tanto local como en CI. Si un
cambio introduce un warning, se arregla en el mismo cambio: no se deja "para después" ni se silencia
con `#pragma`, `<NoWarn>` o `<WarningsNotAsErrors>` salvo que haya una razón concreta y anotada.
Antes de dar por terminado un trabajo que toca código, correr `dotnet build -c Release`.

## Qué es

Bot de Discord (DSharpPlus, .NET 10) para el servidor **Añilist**. Persistencia en base de datos relacional con PostgreSQL.
Idioma del código, commits y comunicación: **español**.

## Arquitectura (Clean Architecture, 4 proyectos en `src/`)

Dirección de dependencias: **Domain ← Application ← Infrastructure ← Bot**. Nunca agregar referencias
inversas.

- **AnilistConEnie.Domain** — entidades, enums, excepciones e interfaces (`IAnilistClient`,
  `Interfaces/Repositories/*`). Son POCOs puros: Domain no referencia paquetes de infraestructura
  (ni Npgsql/Dapper ni `Google.Cloud.*`).
- **AnilistConEnie.Application** — lógica de negocio. Sin dependencias de Discord ni infraestructura.
- **AnilistConEnie.Infrastructure** — repositorios PostgreSQL (Dapper + SPs), incluido
  `YumikoRepository` (base de Yumiko: espejo del vínculo de AniList), `FirebaseService` y
  `FirebaseRepository` (única superficie Firebase que queda: Storage de `/subirimagen` y del avatar de `/aniversario`),
  cliente AniList.
- **AnilistConEnie.Bot** — entry point, comandos, handlers, scheduling, estado, configuración, DI.

## Dónde va el código nuevo

- **Regla/cálculo puro** (sin estado ni dependencias) → clase **estática** en Application
  (`Xp/`, `Actividad/`, `Moderation/`, `Confessions/`, `Challenges/`, `Membership/`, `Charts/`,
  `Anilist/`, `Backups/`, `Fun/`, `Premios/`, `Triggers/`, `Helpers/`).
  Recibe sus datos **por parámetro**; no toca tipos de Discord ni de config.
- **Servicio con dependencias** → clase instancia + DI (ej. `AnilistServerScoreService` en Application,
  `AnilistService`/`GuildMaintenanceService` en Bot).
- **El "seam" con Discord queda en Bot**: resolver `RangoEnum → DiscordRole`, nombres de miembros,
  embeds y charts es responsabilidad del Bot; lo puro (XP↔rango, rankings, accrual, vencimientos) en
  Application.
- Preferí mover lógica de negocio fuera de los comandos/handlers hacia Application antes que
  engordarlos. No sobre-ingenierizar: predicados de una línea de orquestación Discord pueden quedar
  en Bot.

## Convenciones clave

- **Repositorios**: inyectar SIEMPRE por su interfaz de Domain (`IXxxRepository`), nunca la clase
  concreta de Infrastructure. Solo las interfaces están registradas en el contenedor.
- **Base de datos relacional (Dapper)**: es **database-first** y se accede **solo vía stored
  procedures** (funciones PostgreSQL). Los repos de Infrastructure las invocan **por nombre** con
  `commandType: CommandType.StoredProcedure` y parámetros `p_*`; **cero SQL en el código** (ni
  `SELECT * FROM fn()`). Para que `CommandType.StoredProcedure` resuelva funciones (y no `CALL`),
  `DbConnectionFactory` activa `AppContext.SetSwitch("Npgsql.EnableStoredProcedureCompatMode", true)`.
  El esquema y los SPs viven versionados en `db/` (no en código). Los POCOs de Domain mapean los
  resultados (snake_case→PascalCase vía `DefaultTypeMap.MatchNamesWithUnderscores`); la conexión se
  abre con `DbConnectionFactory` (`Infrastructure/Database/`, único archivo que conoce el motor).
- **Migraciones de BD: NO se versionan**. `db/schema/` refleja siempre el **estado actual** de cada
  tabla (el `CREATE` limpio): nada de `ALTER`, bloques `DO $$` de migración ni scripts de datos
  (`INSERT`/`UPDATE` con IDs reales). Cuando un cambio de esquema o una carga de datos requiera SQL
  de migración, **pasarlo en la respuesta del chat** para que el dueño lo corra a mano, y versionar
  solo el estado final.
- **DI de handlers/servicios**: por **constructor** (primary constructors). No usar service locator
  (`IServiceProvider.GetService`) salvo el caso ya establecido de `EventHandlerRegistrar`, donde la
  resolución de cada handler se difiere dentro de un lambda para romper el ciclo
  `DiscordClient → Handler → DiscordBotService → DiscordClient`.
- **Configuración** (ver `Bot/Configuration/`):
  - IDs de Discord (guild, canales, roles, emotes, timezones) → `BotConfiguration` + sección `Ids` de
    `appsettings.json`. `RequireUlong` falla si falta una clave.
  - Reglas de negocio tuneables (thresholds, cooldowns, durations, amounts) → **una sección por
    dominio** en `appsettings.json` (`AntiSpam`, `LimpiezaMiembros`, `Cooldowns`, `Xp`, `MensajesDiarios`,
    `Confesiones`, `SubirImagen`, `Badges`, `Traduccion`, `Logs`, `Imagenes`, `Enlaces`), bindeadas en `BehaviorSettings.cs` con defaults. La lógica de Application recibe esos
    valores por parámetro (no como `const`). No externalizar límites duros de Discord/AniList ni
    cosméticos, salvo las URLs: las de imágenes van en `Imagenes` y las de formularios y APIs externas en `Enlaces`,
    nunca hardcodeadas.
- **Secrets**: se resuelven todos por `IConfiguration` (env var en el server, User Secrets en local):
  `discordToken`, `ConnectionStrings:Database`, `ConnectionStrings:Yumiko`, `Backups:RutaEstado`,
  `Badges:AccountId`, `Badges:KvId`, `Badges:Token` (Workers KV de Cloudflare, imágenes de los badges),
  `Aniversario:Url`, `Aniversario:BotSecret` (opcionales: sin ellos la integración queda apagada) y
  `FIREBASE_CREDENTIALS_DIR` (carpeta que contiene `firebase-anilistconenie.json`). Nada de esto se
  versiona; el setup está en `deploy/README.md`.
- **Aleatoriedad**: usar `Random.Shared` salvo cuando se necesita determinismo por semilla (signos/
  ship en Fun, challenges), que se deja intacto.
- **Catch amplios**: la resiliencia de los loops (no frenar ante miembro/mensaje ausente) es
  intencional. Loguear con `DiscordLogService.LogException(guild, ex, contexto)` sin cambiar el flujo;
  `NotFoundException` es benigno (solo Debug local).
- **Observabilidad** (OTLP a Grafana Cloud, solo en release; detalle en `deploy/README.md` →
  Observabilidad): comandos, eventos y tareas programadas ya abren su span y métrica en
  `Bot/Observabilidad/` (no instrumentarlos a mano). Toda espera de interacción del usuario
  (`WaitForButtonAsync`, `WaitForModalAsync`, `WaitForSelectAsync`, `WaitForEventArgsAsync`, etc.)
  lleva **`.EsperandoUsuario()`**: si no, ese tiempo cuenta como procesamiento y el comando aparece
  como lento. Las métricas solo llevan etiquetas de cardinalidad acotada (nunca ids de usuario/canal,
  que van en trazas y logs): el plan de Grafana Cloud limita las series activas.
- **Tests**: solo **unitarios de lógica pura** de Application, en `tests/AnilistConEnie.Application.Tests`
  (xUnit; carpetas y namespaces espejan los de Application). **Un archivo de tests por clase**
  (`<Clase>Tests.cs`) y métodos nombrados `Metodo_Escenario_Resultado` **en inglés**, conservando el
  nombre original del método bajo prueba (`Corresponde_NoMessages_ReturnsFalse`). Nada de tests de
  integración ni que ejerciten piezas reales (HTTP, Polly, render de charts, base de datos), aunque sea
  con dobles: Infrastructure y Bot no tienen proyecto de tests a propósito. Al agregar o mover lógica a
  Application, agregar sus tests.
- **Estilo**: **no** agregar comentarios ni XML summaries explicando *cómo se resolvió* algo o
  justificando un cambio. Comentar solo lo no obvio del dominio, al nivel del código circundante.

## Dependencias / entorno

- DSharpPlus usa paquetes **nightly/preview** — habilitar versiones preliminares al restaurar.
- `GetInteractivity()` no existe en el nightly: resolver `InteractivityExtension` por DI.
- Está permitido leer internals/decompilados de DSharpPlus para entender comportamiento.

## Comandos

```bash
dotnet restore
dotnet build
dotnet run --project src/AnilistConEnie.Bot
dotnet test
```
