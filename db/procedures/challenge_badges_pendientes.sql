-- Challenges con badges cargados que tienen usuarios que los completaron sin ningún badge registrado,
-- con la cantidad de badges y de esos usuarios pendientes.
CREATE OR REPLACE FUNCTION challenge_badges_pendientes()
RETURNS TABLE(nombre text, link text, badges integer, pendientes integer)
LANGUAGE sql
STABLE
AS $$
    SELECT x.nombre, x.link, x.badges, x.pendientes
    FROM (
        SELECT c.nombre,
               c.link,
               (SELECT count(*) FROM challenge_badges cb WHERE cb.challenge_id = c.id)::integer AS badges,
               (SELECT count(*)
                FROM challenge_usuarios cu
                WHERE cu.challenge_id = c.id
                  AND NOT EXISTS (
                      SELECT 1 FROM challenge_usuario_badges cub
                      WHERE cub.challenge_id = cu.challenge_id AND cub.user_id = cu.user_id
                  ))::integer AS pendientes
        FROM challenges c
    ) x
    WHERE x.badges > 0
      AND x.pendientes > 0
    ORDER BY x.nombre;
$$;
