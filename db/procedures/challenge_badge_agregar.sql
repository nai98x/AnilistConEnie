-- Agrega un badge a un challenge (resolviéndolo por su nombre). Devuelve el id del badge, o NULL si el
-- challenge no existe o ya tiene un badge con esa URL.
CREATE OR REPLACE FUNCTION challenge_badge_agregar(
    p_challenge text,
    p_url       text
) RETURNS bigint
LANGUAGE sql
AS $$
    INSERT INTO challenge_badges (challenge_id, url)
    SELECT c.id, p_url
    FROM challenges c
    WHERE c.nombre = p_challenge
    ON CONFLICT (challenge_id, url) DO NOTHING
    RETURNING id;
$$;
