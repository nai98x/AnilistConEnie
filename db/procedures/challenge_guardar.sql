-- Crea (p_id NULL) o actualiza (por id) un challenge junto con sus badges, en una sola transacción.
-- p_badge_ids y p_badge_urls son la lista completa de badges, en paralelo: un id NULL es un badge nuevo
-- (se agrega al final, en el orden recibido); un id existente conserva el badge y, si cambió, se le
-- actualiza la URL (así los usuarios que ya lo obtuvieron lo mantienen). Los badges que ya no figuran se
-- quitan, junto con sus asignaciones a usuarios. Devuelve el id del challenge, o NULL si p_id no
-- corresponde a ningún challenge.
CREATE OR REPLACE FUNCTION challenge_guardar(
    p_id              bigint,
    p_nombre          text,
    p_link            text,
    p_disponible      boolean,
    p_vencimiento     timestamptz,
    p_max_completados integer,
    p_categoria_id    bigint,
    p_badge_ids       bigint[],
    p_badge_urls      text[]
) RETURNS bigint
LANGUAGE plpgsql
AS $$
DECLARE
    v_id bigint;
BEGIN
    IF p_id IS NULL THEN
        INSERT INTO challenges (nombre, link, disponible, vencimiento, max_completados, categoria_id)
        VALUES (p_nombre, p_link, p_disponible, p_vencimiento, p_max_completados, p_categoria_id)
        RETURNING id INTO v_id;
    ELSE
        UPDATE challenges
        SET nombre = p_nombre,
            link = p_link,
            disponible = p_disponible,
            vencimiento = p_vencimiento,
            max_completados = p_max_completados,
            categoria_id = p_categoria_id
        WHERE id = p_id
        RETURNING id INTO v_id;

        IF v_id IS NULL THEN
            RETURN NULL;
        END IF;
    END IF;

    DELETE FROM challenge_badges
    WHERE challenge_id = v_id
      AND id <> ALL (array_remove(p_badge_ids, NULL));

    UPDATE challenge_badges cb
    SET url = b.url
    FROM unnest(p_badge_ids, p_badge_urls) AS b(id, url)
    WHERE cb.challenge_id = v_id
      AND cb.id = b.id
      AND cb.url <> b.url;

    INSERT INTO challenge_badges (challenge_id, url)
    SELECT v_id, b.url
    FROM unnest(p_badge_ids, p_badge_urls) WITH ORDINALITY AS b(id, url, orden)
    WHERE b.id IS NULL
    ORDER BY b.orden
    ON CONFLICT (challenge_id, url) DO NOTHING;

    RETURN v_id;
END;
$$;
