-- Registra badges (ids) de un challenge (por nombre) a un usuario que lo completó. Ignora los badges de
-- otro challenge y los que el usuario ya tenía. Devuelve cuántos se registraron.
CREATE OR REPLACE FUNCTION challenge_usuario_badges_asignar(
    p_challenge text,
    p_user_id   bigint,
    p_badges    bigint[]
) RETURNS integer
LANGUAGE sql
AS $$
    WITH insertados AS (
        INSERT INTO challenge_usuario_badges (challenge_id, user_id, badge_id)
        SELECT cb.challenge_id, cu.user_id, cb.id
        FROM challenge_badges cb
        JOIN challenges c ON c.id = cb.challenge_id
        JOIN challenge_usuarios cu ON cu.challenge_id = c.id AND cu.user_id = p_user_id
        WHERE c.nombre = p_challenge
          AND cb.id = ANY (p_badges)
        ON CONFLICT DO NOTHING
        RETURNING 1
    )
    SELECT count(*)::integer FROM insertados;
$$;
