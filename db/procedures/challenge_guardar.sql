-- Crea (p_id NULL) o actualiza (por id) un challenge junto con sus badges, en una sola transacción.
-- p_badges es la lista completa de URLs: se quitan las que ya no están y se agregan las nuevas en el
-- orden recibido (las que se conservan mantienen su lugar). Devuelve el id del challenge, o NULL si
-- p_id no corresponde a ningún challenge.
CREATE OR REPLACE FUNCTION challenge_guardar(
    p_id              bigint,
    p_nombre          text,
    p_link            text,
    p_disponible      boolean,
    p_vencimiento     timestamptz,
    p_max_completados integer,
    p_badges          text[]
) RETURNS bigint
LANGUAGE plpgsql
AS $$
DECLARE
    v_id bigint;
BEGIN
    IF p_id IS NULL THEN
        INSERT INTO challenges (nombre, link, disponible, vencimiento, max_completados)
        VALUES (p_nombre, p_link, p_disponible, p_vencimiento, p_max_completados)
        RETURNING id INTO v_id;
    ELSE
        UPDATE challenges
        SET nombre = p_nombre,
            link = p_link,
            disponible = p_disponible,
            vencimiento = p_vencimiento,
            max_completados = p_max_completados
        WHERE id = p_id
        RETURNING id INTO v_id;

        IF v_id IS NULL THEN
            RETURN NULL;
        END IF;
    END IF;

    DELETE FROM challenge_badges
    WHERE challenge_id = v_id
      AND url <> ALL (p_badges);

    INSERT INTO challenge_badges (challenge_id, url)
    SELECT v_id, b.url
    FROM unnest(p_badges) WITH ORDINALITY AS b(url, orden)
    ORDER BY b.orden
    ON CONFLICT (challenge_id, url) DO NOTHING;

    RETURN v_id;
END;
$$;
