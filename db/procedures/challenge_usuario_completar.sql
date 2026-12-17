-- Suma un completado al usuario para un challenge (resolviéndolo por su nombre), acumulando la XP, y en
-- la misma transacción le suma esa XP (total y categoría challenges) en xp_usuarios y le registra los
-- badges obtenidos (p_badges: ids de badges del challenge; los que ya tenía se conservan sin duplicar).
-- Devuelve la cantidad de completados resultante, o NULL si el challenge no existe o el usuario ya
-- llegó al máximo de completados permitido (en ese caso no se suma XP ni badges).
CREATE OR REPLACE FUNCTION challenge_usuario_completar(
    p_nombre  text,
    p_user_id bigint,
    p_xp      integer,
    p_fecha   timestamptz,
    p_badges  bigint[]
) RETURNS integer
LANGUAGE plpgsql
AS $$
DECLARE
    v_completados integer;
BEGIN
    INSERT INTO challenge_usuarios (challenge_id, user_id, xp, fecha, completados)
    SELECT c.id, p_user_id, p_xp, p_fecha, 1
    FROM challenges c
    WHERE c.nombre = p_nombre
    ON CONFLICT (challenge_id, user_id) DO UPDATE
        SET xp = challenge_usuarios.xp + EXCLUDED.xp,
            fecha = EXCLUDED.fecha,
            completados = challenge_usuarios.completados + 1
        WHERE challenge_usuarios.completados < (
            SELECT c.max_completados FROM challenges c WHERE c.id = challenge_usuarios.challenge_id
        )
    RETURNING completados INTO v_completados;

    IF v_completados IS NOT NULL THEN
        PERFORM xp_usuario_add(p_user_id, p_xp, 0, p_xp, 0, 0, 0, 1);

        INSERT INTO challenge_usuario_badges (challenge_id, user_id, badge_id)
        SELECT cb.challenge_id, p_user_id, cb.id
        FROM challenge_badges cb
        JOIN challenges c ON c.id = cb.challenge_id
        WHERE c.nombre = p_nombre
          AND cb.id = ANY (p_badges)
        ON CONFLICT DO NOTHING;
    END IF;

    RETURN v_completados;
END;
$$;
