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

## Stack tecnológico

| Tecnología | Para qué se usa |
|---|---|
| **.NET 10** | Lenguaje de programación para toda la solución |
| **DSharpPlus** | Librería de Discord (se usan paquetes *nightly/preview*) |
| **PostgreSQL (Dapper)** | Base de datos, *database-first* y accedida vía stored procedures |
| **Cloudflare (Workers + KV)** | Imágenes de los badges de challenges y de `/subirimagen`, con link fijo |
| **AniList GraphQL API** | Datos de animes, mangas y perfiles |
| **ASP.NET Core (Kestrel) / Tailscale Funnel** | Callback OAuth de la vinculación de AniList |
| **LibreTranslate** | Traducciones, con una instancia local |
| **ScottPlot / SkiaSharp** | Generación de charts |
| **Serilog** | Logging a consola, archivo y OTLP |
| **OpenTelemetry / Grafana Cloud** | Logs, trazas y métricas del bot desplegado |

## Dependencias externas

| Servicio | Para qué se usa |
|---|---|
| **Discord** | Todo el bot |
| **AniList** | Perfiles, puntajes, búsquedas y vinculación de cuentas |
| **Tailscale Funnel** | Publicar el callback de la vinculación de AniList |
| **Cloudflare** | Imágenes de los badges de challenges y de `/fun subirimagen` |
| **Firebase Storage** | Imágenes fijas del bot (bienvenida, despedida, cumpleaños, confesiones, etc.) e imágenes antiguas subidas con `/fun subirimagen` |
| **Sitio del aniversario** | `/aniversario` y avisos de cambios y salidas de participantes |
| **LibreTranslate** | Traducir mensajes, `/fun horoscopo` y `/fun florida_man` |
| **Horoscope API** | `/fun horoscopo` |
| **Florida Man API** | `/fun florida_man` |
| **Google Forms** | Formularios de sugerencias de la PDD y del horóscopo |
| **Grafana Cloud** | Logs, métricas, trazas y alertas |
| **Backblaze B2** | Backup diario de la base de datos |
| **GitHub Actions** | Build, tests y deploy |
