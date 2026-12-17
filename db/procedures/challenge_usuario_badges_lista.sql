-- Badges que tiene asignados un usuario, con su challenge. numero es la posición del badge dentro de su
-- challenge (Badge 1, Badge 2…) y total la cantidad de badges del challenge.
CREATE OR REPLACE FUNCTION challenge_usuario_badges_lista(p_user_id bigint)
RETURNS TABLE(challenge text, link text, categoria_id bigint, badge_id bigint, url text, numero integer, total integer)
LANGUAGE sql
STABLE
AS $$
    SELECT c.nombre, c.link, c.categoria_id, cb.id, cb.url, cb.numero, cb.total
    FROM challenge_usuario_badges cub
    JOIN challenges c ON c.id = cub.challenge_id
    JOIN (
        SELECT id,
               url,
               row_number() OVER (PARTITION BY challenge_id ORDER BY id)::integer AS numero,
               count(*) OVER (PARTITION BY challenge_id)::integer AS total
        FROM challenge_badges
    ) cb ON cb.id = cub.badge_id
    WHERE cub.user_id = p_user_id;
$$;
