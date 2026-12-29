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
- **PostgreSQL (Dapper)** — *database-first* y accedida vía stored procedures.
- **Firebase** — Uso en Storage (imágenes de `/subirimagen`).
- **Cloudflare (Workers + KV)** — imágenes de los badges de challenges, con link fijo.
- **AniList GraphQL API** — datos de animes, mangas y perfiles.
- **ASP.NET Core (Kestrel) / Tailscale Funnel** — callback OAuth de la vinculación de AniList.
- **LibreTranslate** — traducciones, con una instancia local.
- **ScottPlot / SkiaSharp** — generación de charts.
- **Serilog** — logging a consola, archivo y OTLP.
- **OpenTelemetry / Grafana Cloud** — logs, trazas y métricas del bot desplegado.

## Requisitos y ejecución

- .NET 10 SDK.
- Restaurar paquetes (algunos de DSharpPlus son *preview*, hay que permitir versiones preliminares):

```bash
dotnet restore
```

- Configurar el bot (token, credenciales y connection strings): ver
  [Setup en local](deploy/README.md#setup-en-local-una-sola-vez).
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
