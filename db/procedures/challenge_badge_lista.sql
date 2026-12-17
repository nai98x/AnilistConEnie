-- Badges de un challenge (por nombre), en el orden en que se cargaron.
CREATE OR REPLACE FUNCTION challenge_badge_lista(p_challenge text)
RETURNS TABLE(nombre text, url text)
LANGUAGE sql
STABLE
AS $$
    SELECT cb.nombre, cb.url
    FROM challenge_badges cb
    JOIN challenges c ON c.id = cb.challenge_id
    WHERE c.nombre = p_challenge
    ORDER BY cb.id;
$$;
