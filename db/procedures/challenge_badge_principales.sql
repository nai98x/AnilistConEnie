-- Primer badge (el de menor id) de cada challenge que tiene badges.
CREATE OR REPLACE FUNCTION challenge_badge_principales()
RETURNS TABLE(challenge text, url text)
LANGUAGE sql
STABLE
AS $$
    SELECT DISTINCT ON (cb.challenge_id) c.nombre, cb.url
    FROM challenge_badges cb
    JOIN challenges c ON c.id = cb.challenge_id
    ORDER BY cb.challenge_id, cb.id;
$$;
