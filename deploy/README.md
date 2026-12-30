# Deploy y setup del server

Todo lo que corre en la máquina: el bot y el backup de la base. Ambos son **user services** de
systemd bajo el mismo usuario (requiere `loginctl enable-linger`).

- `anilistconenie.service` — el bot.
- `backup-db.sh`, `backup-db.service`, `backup-db.timer`, `backup.env.example` — el backup diario.

El CI **solo despliega el bot**: cuando se toca cualquier otro archivo de esta carpeta hay que
copiarlo al server a mano.

---

# El bot

El bot se deploya por **CI/CD en GitHub Actions** (`.github/workflows/deploy.yml`). El job corre en
un runner **hosted de GitHub** (`ubuntu-latest`): `push` a `main` → restore → build → test →
`dotnet publish -r linux-arm64 --no-self-contained` → empaqueta un `publish.tar.gz` → lo copia al
server por **SCP** → por **SSH** lo descomprime en una carpeta aparte, detiene el bot, la pone en lugar de
`~/bots/AnilistConEnie-app` (los `logs/` se conservan) y lo arranca con `systemctl --user`. Si el paquete
llega roto, el deploy falla sin tocar el bot que está corriendo. Los deploys van de a uno (`concurrency`).

La versión reemplazada queda en `~/bots/AnilistConEnie-app.anterior`. Para volver a ella:

```bash
cd ~/bots
systemctl --user stop anilistconenie
rm -rf AnilistConEnie-app.fallida
mv AnilistConEnie-app AnilistConEnie-app.fallida && mv AnilistConEnie-app.anterior AnilistConEnie-app
mv AnilistConEnie-app.fallida/logs AnilistConEnie-app/logs
systemctl --user start anilistconenie
```

El proceso lo administra **systemd (servicio de usuario)**: sobrevive a la sesión SSH del deploy,
reinicia solo y loguea en journald.

El bot necesita **diez claves** para arrancar, ninguna versionada:

- `discordToken` — token del bot de Discord.
- `ConnectionStrings:Database` — connection string de la base de datos.
- `ConnectionStrings:Yumiko` — connection string de la base de **Yumiko** (otra base, con su propio
  rol), donde se espeja el vínculo de AniList.
- `Backups:RutaEstado` — **solo en release**: ruta del archivo de marca del backup. No es un secreto,
  pero no va en `appsettings.json` porque es público. Tiene que coincidir con el `ESTADO` de
  `~/.config/anilist-backup/backup.env` (ver más abajo).
- `VinculacionAnilist:ClientSecret` — secret del cliente OAuth de AniList (ver
  [Vinculación de AniList](#vinculación-de-anilist-tailscale-funnel)).
- `VinculacionAnilist:RedirectUri` — URL pública del callback (la de Tailscale Funnel). No es un
  secreto, pero no va en `appsettings.json` porque el repo es público.
- `Badges:AccountId`, `Badges:KvId` y `Badges:Token` — cuenta, namespace de Workers KV y token de
  Cloudflare con los que `/challenges set` sube las imágenes de los badges. El token solo necesita el
  permiso de escritura de *Workers KV Storage*, que también cubre listar y eliminar.
- `SubirImagen:KvId` — namespace de Workers KV donde `/imagenes subir` guarda las imágenes. Usa la
  cuenta y el token de `Badges`.

Las diez se resuelven por el **mismo mecanismo** (`IConfiguration`): en el servidor por variable de
entorno (las setea el unit de systemd) y en local por User Secrets. Son obligatorias; si falta
cualquiera, el bot falla al arrancar. La excepción es `Backups:RutaEstado`: el chequeo de backup es
del bot desplegado, así que en compilaciones DEBUG no se registra ni se pide.

La integración con el sitio del aniversario (`/aniversario` y los avisos de cambios y salidas) usa dos
claves más, por el mismo mecanismo. Son opcionales: si faltan, el bot arranca igual, sin la integración,
y deja un warning.

- `Aniversario:Url` — origen del sitio, sin ruta.
- `Aniversario:BotSecret` — secreto compartido con el sitio (su `BOT_SECRET`). Es exclusivo para esto
  y se genera con `openssl rand -hex 32`; si se rota, hay que cambiarlo en los dos lados.

Se apaga entera con `Aniversario:Habilitado` en `false` en `appsettings.json` (o
`Aniversario__Habilitado=false` en el servidor) y reiniciando el bot: tampoco se registra el comando.

El resto de la configuración sí se versiona, en `src/AnilistConEnie.Bot/appsettings.json`: la sección
`Ids` (servidor, canales, roles, emotes y timezones; se bindea en `BotConfiguration.cs`) y una sección
por dominio con las reglas de negocio configurables (se bindean en `BehaviorSettings.cs`, con defaults).

## Setup en local (una sola vez)

```bash
dotnet user-secrets --project src/AnilistConEnie.Bot set discordToken "TU_TOKEN"
dotnet user-secrets --project src/AnilistConEnie.Bot \
  set "ConnectionStrings:Database" 'Host=...;Port=...;Database=...;Username=...;Password=...'
dotnet user-secrets --project src/AnilistConEnie.Bot \
  set "ConnectionStrings:Yumiko" 'Host=...;Port=...;Database=...;Username=...;Password=...'
dotnet user-secrets --project src/AnilistConEnie.Bot set "VinculacionAnilist:ClientSecret" '...'
dotnet user-secrets --project src/AnilistConEnie.Bot \
  set "VinculacionAnilist:RedirectUri" https://<maquina>.<tailnet>.ts.net/anilist/callback
dotnet user-secrets --project src/AnilistConEnie.Bot set "Badges:AccountId" '...'
dotnet user-secrets --project src/AnilistConEnie.Bot set "Badges:KvId" '...'
dotnet user-secrets --project src/AnilistConEnie.Bot set "Badges:Token" '...'
dotnet user-secrets --project src/AnilistConEnie.Bot set "SubirImagen:KvId" '...'
dotnet user-secrets --project src/AnilistConEnie.Bot set "Aniversario:Url" https://<sitio>
dotnet user-secrets --project src/AnilistConEnie.Bot set "Aniversario:BotSecret" '...'
```

El bot hostea el callback con Kestrel, así que además del runtime de .NET necesita el de ASP.NET Core
(en Arch: `aspnet-runtime` y `aspnet-targeting-pack`).

(`Backups:RutaEstado` no hace falta en local: en DEBUG el chequeo de backup no corre).

> Si la password tiene `$`, usá comillas **simples** al setear el secret: en fish/bash las dobles lo
> expanden y la guardan incompleta.

## Setup en el server (una sola vez)

1. Crear directorios estables:

   ```bash
   mkdir -p ~/bots/secrets ~/bots/AnilistConEnie-app
   ```

2. Colocar en `~/bots/secrets/` los archivos que **no se versionan**:
   - `anilistconenie.env` con el token de Discord y las connection strings (acá lo lee systemd, no un
     shell: los valores van literales, sin comillas):

     ```
     discordToken=...
     ConnectionStrings__Database=Host=localhost;Port=...;Database=...;Username=...;Password=...
     ConnectionStrings__Yumiko=Host=...;Port=...;Database=...;Username=...;Password=...
     Backups__RutaEstado=/home/USUARIO/.config/anilist-backup/ultimo-ok
     VinculacionAnilist__ClientSecret=...
     VinculacionAnilist__RedirectUri=https://<maquina>.<tailnet>.ts.net/anilist/callback
     Badges__AccountId=...
     Badges__KvId=...
     Badges__Token=...
     SubirImagen__KvId=...
     Aniversario__Url=https://<sitio>
     Aniversario__BotSecret=...
     OTEL_EXPORTER_OTLP_ENDPOINT=https://otlp-gateway-prod-<region>.grafana.net/otlp
     OTEL_EXPORTER_OTLP_HEADERS=Authorization=Basic <token de Grafana Cloud>
     ```

     Las dos `OTEL_*` son opcionales (ver [Observabilidad](#observabilidad)): sin el endpoint el bot
     arranca igual y no exporta nada.

     `Backups__RutaEstado` no admite `%h` ni `$HOME`: systemd no expande nada en un
     `EnvironmentFile`, va la ruta absoluta.

   Seguridad de estos archivos y de la conexión:
   - `chmod 700 ~/bots/secrets && chmod 600 ~/bots/secrets/*` — solo el usuario del servicio debe
     poder leerlos.
   - La BD corre en el mismo server y el bot se conecta por localhost: no hace falta TLS (el
     tráfico no sale de la máquina), pero PostgreSQL debe escuchar **solo** en localhost
     (`listen_addresses = 'localhost'`, verificable con `ss -tlnp | grep 5432`) y `pg_hba.conf`
     debe exigir `scram-sha-256` para conexiones locales. Si la BD se mudara a otra máquina,
     ahí sí agregar `SSL Mode=Require` (o `VerifyFull`) a la connection string.
   - El usuario de la BD no debe ser superuser: alcanza con `CONNECT` a la base, `USAGE` del schema
     y `EXECUTE` sobre las funciones de `db/procedures/` (más los permisos de tabla que esas
     funciones necesiten si no son `SECURITY DEFINER`).

3. Instalar el servicio (`anilistconenie.service` de este directorio):

   ```bash
   cp deploy/anilistconenie.service ~/.config/systemd/user/
   loginctl enable-linger "$USER"        # arranca sin sesión iniciada
   systemctl --user daemon-reload
   systemctl --user enable anilistconenie
   ```

4. Instalar las fuentes de respaldo de los gráficos (en el repo solo viaja Inter, en `Fonts/`). Sin
   ellas los emojis, símbolos (✦, ✩), letras decorativas (𝓐) y caracteres japoneses/chinos/coreanos
   de los nicknames salen como un carácter genérico:

   ```bash
   sudo dnf install google-noto-emoji-color-fonts google-noto-sans-cjk-ttc-fonts google-noto-sans-symbols-fonts
   ```

   Noto Sans Symbols 2 y Noto Sans Math no tienen paquete en Oracle Linux 8: se bajan de
   [notofonts](https://github.com/notofonts) (o se copian de otra máquina) y se dejan a mano en
   `/usr/share/fonts/noto-extra/` (`NotoSansSymbols2-Regular.ttf`, `NotoSansMath-Regular.ttf`, con
   `chmod 644`). No hace falta `fc-cache`: Skia lee `/usr/share/fonts/` directo, basta reiniciar el bot.

5. En GitHub (Settings → Secrets and variables → Actions), configurar los secrets que usa el deploy
   por SSH/SCP:
   - `HOST` — host o IP del server.
   - `HOST_KEY` — clave pública del server (salida de `cat /etc/ssh/ssh_host_ed25519_key.pub` en el server).
     El deploy se corta si no coincide; hay que actualizarla si se reinstala el server.
   - `USERNAME` — usuario SSH (el mismo que corre el servicio de systemd).
   - `PRIVATE_KEY` — clave privada SSH con acceso a ese usuario.

## Observabilidad

El bot exporta por **OTLP** (Grafana Cloud) logs, trazas y métricas:

- **Logs**: todo lo que pasa por Serilog, con el trace/span id cuando ocurre dentro de una traza. Los
  escritos durante un comando llevan `command`, `command_type`, `user_id` y `channel_id`; los de un
  evento, `event`; los de una tarea programada, `task`. En Loki se filtran directo, ej.
  `{service_name="anilistconenie"} | command = "usuarios birthdays"`.
- **Trazas**: un span raíz por comando (`comando xp rank`), evento de Discord (`evento MessageCreated`)
  y tarea programada (`tarea DailyScheduledService`), con las llamadas HTTP (Discord REST, AniList,
  etc.) y las queries a PostgreSQL (Npgsql) que hace adentro como hijas.
- **Métricas**: runtime de .NET (GC, threads, memoria), duración de requests de HttpClient (por host,
  método, status y error, con los mismos 8 buckets que las propias) y duración de queries y pool de
  conexiones de Npgsql; el resto de los instrumentos de esas librerías se descarta para no gastar series,
  más las propias del bot:
  - `bot_command_duration_seconds` (histograma) — por `command`, `type` (slash/text/user/message) y
    `outcome` (`ok`/`error`/`checks_failed`). Su `_count` es la cantidad de ejecuciones.
    Mide el **tiempo de respuesta**: el tramo de trabajo más largo entre esperas de interacción del
    usuario (botones, selects, modales), o sea la carga inicial o la peor respuesta a un botón, sin sumar
    las páginas que se recorran. Toda espera nueva de interactivity tiene que llevar
    `.EsperandoUsuario()`; en la traza el total de espera queda como `bot.user_wait.duration`.
  - `bot_event_duration_seconds` — por `event` (ej. `MessageCreated`) y `outcome`, también en tiempo
    de respuesta.
  - `bot_task_duration_seconds` — por `task` (ej. `DailyScheduledService`) y `outcome`.
  - `bot_gateway_latency_milliseconds` — latencia del heartbeat con el gateway de Discord.
  - `bot_anilist_up` / `bot_anilist_latency_milliseconds` — sonda a la API de AniList que corre cada
    5 minutos desde `MinuteScheduledService` (la consulta liviana de rate limit, con tope de 15 s): `up` es
    1/0 según si respondió la última y `latency` la de la última respuesta exitosa (incluye reintentos
    y esperas por rate limit del cliente). Al pasar de disponible a caído se loguea un Warning.
  - `bot_messages_total` — mensajes del servidor por `kind`: `activity` (cuentan para XP y mensajes
    diarios), `other` (de usuarios, en canales excluidos o sin contenido válido) y `bot`. Los de
    usuarios llevan además `channel` (nombre del canal; los hilos y posts de foro cuentan en su canal
    padre, así la cantidad de series queda acotada a los canales del servidor).
  - `bot_xp_total` — XP por `source` (`mensaje`, `booster`, `multiplicador`, `grinch`, `admin`) y `operation`
    (`add`/`remove`). Las transferencias entre cuentas no cuentan: no crean XP nueva.
  - `bot_rank_changes_total` — cambios de rango por `rank` (el nuevo) y `direction` (`up`/`down`).

  Las métricas propias solo llevan etiquetas acotadas (nada de ids de usuario/canal ni hilos sueltos, que van en las
  trazas): el plan gratuito de Grafana Cloud limita las **series activas**.

Se configura **solo** con las variables de entorno estándar de OpenTelemetry; si
`OTEL_EXPORTER_OTLP_ENDPOINT` no está definida no se registra nada:

| Variable | Dónde | Valor |
| --- | --- | --- |
| `OTEL_SERVICE_NAME` | unit de systemd | `anilistconenie` |
| `OTEL_RESOURCE_ATTRIBUTES` | unit de systemd | `service.namespace=bots-logs-group` |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | unit de systemd | `http/protobuf` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `anilistconenie.env` | gateway OTLP del stack de Grafana Cloud |
| `OTEL_EXPORTER_OTLP_HEADERS` | `anilistconenie.env` | `Authorization=Basic <token>` (**secreto**) |

Los valores de endpoint y token salen de Grafana Cloud → *Connections* → *OpenTelemetry (OTLP)*.
En el `.env` el header va literal, sin comillas (systemd respeta el espacio después de `Basic`).

Como el unit cambió, después de copiarlo hay que recargarlo (el CI no lo toca):

```bash
cp deploy/anilistconenie.service ~/.config/systemd/user/
systemctl --user daemon-reload
systemctl --user restart anilistconenie
```

**En local** (compilación DEBUG) no se exporta nada aunque las variables estén definidas: la
observabilidad es solo del bot desplegado.

**Contar ejecuciones o errores aislados**: con los logs (`count_over_time`), no con `increase()` sobre
las métricas. Cada serie nace en 1 después de un reinicio, así que `increase()` no ve la primera
ocurrencia. Además `outcome` queda en `ok` cuando falla solo un paso de una tarea programada. En las
consultas de logs, `detected_level` y `task` son metadatos y se filtran después de las llaves
(`{service_name="anilistconenie"} | detected_level="error"`): adentro no coinciden con nada.

**Dashboard**: `grafana/dashboard-bot.json` se importa en Grafana (*Dashboards → New → Import →
Upload dashboard JSON file*). Los datasources de métricas y logs se eligen con las variables de
arriba del dashboard, así que el JSON no depende del nombre del stack. Las queries de métricas
filtran por `job=~".*/anilistconenie"` (Grafana Cloud arma `job` como
`<service.namespace>/<service.name>`), así no se mezclan las métricas `bot_*` de otros servicios que
exportan al mismo stack (ej. Yumiko). Si se modifica en Grafana,
exportarlo (*Share → Export → Save to file*, sin "Export for sharing externally") y reemplazar el
archivo para que quede versionado.

## Vinculación de AniList (Tailscale Funnel)

El botón **Vincular AniList** usa el flujo *Authorization Code* de AniList: el bot le da al miembro
un enlace de autorización personal (con un `state` de un solo uso que vence según
`VinculacionAnilist:ValidezEnlaceMinutos`) y AniList lo redirige a `VinculacionAnilist:RedirectUri`,
donde el bot canjea el código por el token y completa la vinculación. Es el único flujo de
vinculación: el cliente de AniList del bot tiene como redirect URI la del callback.

El callback lo atiende Kestrel dentro del mismo proceso, escuchando **solo en `127.0.0.1`**
(`VinculacionAnilist:PuertoLocal`). Lo publica **Tailscale Funnel**: el agente de Tailscale sale
hacia afuera, así que no se abre ningún puerto en el firewall ni en la VCN de Oracle y la IP del
server no queda expuesta (el tráfico entra por los relays de Tailscale).

Setup (una sola vez):

1. Runtime de ASP.NET Core en el server, del mismo origen que el runtime de .NET ya instalado (ej.
   `sudo dnf install aspnetcore-runtime-10.0`). Sin él el bot no arranca (`You must install or update
   .NET to run this application` con `Microsoft.AspNetCore.App`).
2. Instalar Tailscale y loguear el server:

   ```bash
   sudo dnf config-manager --add-repo https://pkgs.tailscale.com/stable/oracle/8/tailscale.repo
   sudo dnf install tailscale
   sudo systemctl enable --now tailscaled
   sudo tailscale up
   ```

   En la consola de Tailscale (Machines → el server → *Disable key expiry*) desactivar el vencimiento
   de la clave: si vence, el Funnel se corta sin aviso.

3. En la consola de Tailscale: habilitar **MagicDNS** y **HTTPS Certificates** (DNS) y dar el atributo
   `funnel` al nodo en la policy (la primera vez, `tailscale funnel` imprime el link para hacerlo).
4. Publicar el puerto del callback (`--bg` lo deja persistente entre reinicios):

   ```bash
   sudo tailscale funnel --bg http://127.0.0.1:5080
   tailscale funnel status
   ```

   La URL pública queda `https://<maquina>.<tailnet>.ts.net`. Se apunta a `127.0.0.1` y no a
   `localhost` porque Kestrel escucha solo en IPv4 y `localhost` puede resolver a `::1`.
5. En [AniList → Settings → Developer](https://anilist.co/settings/developer), en el cliente de AniList del bot,
   poner como Redirect URL `https://<maquina>.<tailnet>.ts.net/anilist/callback` (AniList admite una
   sola por cliente). Su id va en `VinculacionAnilist:ClientId` de `appsettings.json`, y el secret y
   la URL en `anilistconenie.env`. Para probar en local conviene un cliente aparte con redirect
   `http://localhost:5080/anilist/callback`, cargado en User Secrets.
6. Verificar: `curl -i https://<maquina>.<tailnet>.ts.net/anilist/callback` responde `400` con la
   página de enlace vencido.
7. Después del deploy, correr `/configurarbienvenida` y borrar el mensaje de bienvenida anterior (el
   botón nuevo solo existe en el mensaje recreado).

## Operación

```bash
systemctl --user status anilistconenie
journalctl --user -u anilistconenie -f
systemctl --user restart anilistconenie
```

---

# Backup de la base

Dump diario de PostgreSQL, cifrado, subido a un remote de rclone, conservando las últimas N copias.

Los valores concretos (base, remote, bucket) **no se versionan**: viven en
`~/.config/anilist-backup/backup.env` en el server. Ver `backup.env.example`.

## Piezas

- `backup-db.sh` → `~/bin/backup-db.sh` (`chmod +x`)
- `backup-db.service` / `backup-db.timer` → `~/.config/systemd/user/`
- `backup.env.example` → copiar a `~/.config/anilist-backup/backup.env` (`chmod 600`) y completar

Si el script queda desactualizado el backup puede seguir subiendo y fallar después, sin que se note
salvo por el aviso del bot.

## Requisitos en el server

1. **rclone** en `~/bin/rclone` con un remote configurado (`rclone config`).
   Si la key del proveedor está restringida a un bucket, `rclone lsd remote:` falla por diseño:
   verificar con `rclone lsf remote:bucket`.

2. **Rol de solo lectura** para el dump (el rol del bot solo tiene `EXECUTE` sobre las funciones):

   ```sql
   CREATE ROLE backup_ro LOGIN PASSWORD '...';
   GRANT CONNECT ON DATABASE <base> TO backup_ro;
   GRANT USAGE ON SCHEMA public TO backup_ro;
   GRANT pg_read_all_data TO backup_ro;  -- PostgreSQL 14+
   ```

   Y `~/.pgpass` (`chmod 600`) con `localhost:5432:<base>:backup_ro:<password>`.

3. **Passphrase** de cifrado en `~/.config/anilist-backup/passphrase` (`chmod 600`), generada con
   `head -c 32 /dev/urandom | base64`. **Guardarla fuera del server** (gestor de contraseñas): es el
   único dato del setup que no se puede recuperar si se pierde la máquina, y sin ella los backups no
   sirven para nada.

4. Si el proveedor versiona objetos (ej. Backblaze B2), configurar el lifecycle del bucket en
   *keep only the last version*. Si no, las versiones ocultas de los borrados se acumulan y facturan.

## Instalación

```bash
chmod +x ~/bin/backup-db.sh
systemctl --user daemon-reload
systemctl --user enable --now backup-db.timer
systemctl --user list-timers backup-db.timer
```

`OnCalendar` se interpreta en la **hora local del server**, no en UTC.

## Restore

```bash
rclone copy <remote>/<archivo>.dump.gpg /tmp/
gpg --batch --pinentry-mode loopback --passphrase-file ~/.config/anilist-backup/passphrase \
    -o /tmp/v.dump -d /tmp/<archivo>.dump.gpg
pg_restore -d <base_destino> --no-owner --clean --if-exists /tmp/v.dump
```

`--no-owner` porque el dump lo genera `backup_ro` y el restore corre con otro rol.

El dump cubre una sola base: **no incluye los roles ni sus permisos**, que se recrean con el SQL de
arriba y lo de `db/README.md`. Tampoco cubre el `anilistconenie.env` de
`~/bots/secrets/`, que no está versionado.

## Aviso de fallos

Después de subir, el script escribe la fecha en el archivo de `ESTADO`. El bot
(`BackupScheduledService`) lo lee todos los días a las 09:00 y, si la marca no es la de hoy, avisa en
el canal de config. La ruta le llega al bot por la variable de entorno `Backups__RutaEstado` (no va en
`appsettings.json`, que es público) y tiene que coincidir con la del `backup.env`.

Verifica que el script terminó bien, no que el archivo siga existiendo en el proveedor: cubre los
fallos reales (timer caído, credenciales vencidas, dump roto) pero no que alguien borre el bucket.

## Verificación

Conviene reprobar el restore cada tanto contra una base descartable, comparando contra la viva:

```bash
psql -c "select count(*) from usuarios"                                       # base viva
psql -d prueba_restore -c "select count(*) from usuarios"
psql -d prueba_restore -c "select count(*) from pg_proc where pronamespace = 'public'::regnamespace"
```

El último tiene que coincidir con la cantidad de archivos de `db/procedures/`.

El journal de usuario puede no estar persistido; en ese caso los logs se leen desde el system journal:

```bash
sudo journalctl _SYSTEMD_USER_UNIT=backup-db.service -n 50 --no-pager
```
