-- A todos los que completaron un challenge que da un solo badge les asigna ese badge (los que ya lo
-- tenían se saltean). Devuelve, por cada challenge con al menos un completado, cuántos badges tiene,
-- cuántos usuarios lo completaron y cuántas asignaciones nuevas se hicieron.
CREATE OR REPLACE FUNCTION challenge_badges_asignar_unicos()
RETURNS TABLE(nombre text, badges integer, usuarios integer, asignados integer)
LANGUAGE sql
AS $$
    WITH unicos AS (
        SELECT cb.challenge_id, min(cb.id) AS badge_id
        FROM challenge_badges cb
        GROUP BY cb.challenge_id
        HAVING count(*) = 1
    ),
    insertados AS (
        INSERT INTO challenge_usuario_badges (challenge_id, user_id, badge_id)
        SELECT cu.challenge_id, cu.user_id, u.badge_id
        FROM challenge_usuarios cu
        JOIN unicos u ON u.challenge_id = cu.challenge_id
        ON CONFLICT DO NOTHING
        RETURNING challenge_usuario_badges.challenge_id
    )
    SELECT c.nombre,
           (SELECT count(*) FROM challenge_badges cb WHERE cb.challenge_id = c.id)::integer,
           (SELECT count(*) FROM challenge_usuarios cu WHERE cu.challenge_id = c.id)::integer,
           (SELECT count(*) FROM insertados i WHERE i.challenge_id = c.id)::integer
    FROM challenges c
    WHERE EXISTS (SELECT 1 FROM challenge_usuarios cu WHERE cu.challenge_id = c.id)
    ORDER BY c.nombre;
$$;
