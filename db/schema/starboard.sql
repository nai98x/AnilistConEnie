-- Mensajes destacados con ⭐. Una fila por mensaje original. El autor no es FK: también se destacan
-- mensajes de bots y de gente que nunca se vinculó.
-- El historial anterior al starboard propio apunta al canal del bot externo que se usaba antes.
CREATE TABLE IF NOT EXISTS starboard (
    mensaje_id           bigint      PRIMARY KEY,
    canal_id             bigint      NOT NULL,        -- canal o hilo del mensaje original
    autor_id             bigint      NOT NULL,        -- ID de Discord
    contenido            text        NOT NULL,        -- vacío si el mensaje era solo imágenes
    estrellas            integer     NOT NULL,
    fecha                timestamptz NOT NULL,        -- cuándo se escribió el mensaje original
    starboard_canal_id   bigint      NOT NULL,
    starboard_mensaje_id bigint      NOT NULL UNIQUE
);

CREATE INDEX IF NOT EXISTS ix_starboard_autor ON starboard (autor_id, estrellas DESC);
