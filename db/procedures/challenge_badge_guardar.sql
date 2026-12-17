-- Agrega un badge a un challenge (resolviéndolo por su nombre) o, si ya tiene uno con ese nombre,
-- actualiza su URL. Devuelve el id del badge, o NULL si el challenge no existe.
CREATE OR REPLACE FUNCTION challenge_badge_guardar(
    p_challenge text,
    p_nombre    text,
    p_url       text
) RETURNS bigint
LANGUAGE sql
AS $$
    INSERT INTO challenge_badges (challenge_id, nombre, url)
    SELECT c.id, p_nombre, p_url
    FROM challenges c
    WHERE c.nombre = p_challenge
    ON CONFLICT (challenge_id, nombre) DO UPDATE
        SET url = EXCLUDED.url
    RETURNING id;
$$;
