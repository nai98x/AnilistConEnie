-- Guarda un mensaje destacado; si ya estaba, actualiza el contenido, las estrellas y dónde está publicado.
CREATE OR REPLACE FUNCTION starboard_upsert(
    p_mensaje_id           bigint,
    p_canal_id             bigint,
    p_autor_id             bigint,
    p_contenido            text,
    p_estrellas            integer,
    p_fecha                timestamptz,
    p_starboard_canal_id   bigint,
    p_starboard_mensaje_id bigint
) RETURNS void
LANGUAGE sql
AS $$
    INSERT INTO starboard (mensaje_id, canal_id, autor_id, contenido, estrellas, fecha, starboard_canal_id, starboard_mensaje_id)
    VALUES (p_mensaje_id, p_canal_id, p_autor_id, p_contenido, p_estrellas, p_fecha, p_starboard_canal_id, p_starboard_mensaje_id)
    ON CONFLICT (mensaje_id) DO UPDATE
        SET contenido = EXCLUDED.contenido,
            estrellas = EXCLUDED.estrellas,
            starboard_canal_id = EXCLUDED.starboard_canal_id,
            starboard_mensaje_id = EXCLUDED.starboard_mensaje_id;
$$;
