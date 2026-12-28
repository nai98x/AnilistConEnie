-- Reemplaza los badges que tiene un usuario en un challenge que ya completó (resuelto por su nombre) por
-- los de p_badges: ids de badges del challenge; los que no son de ese challenge se ignoran. No toca la XP
-- ni la cantidad de completados. Devuelve false, sin cambiar nada, si el usuario no completó el challenge.
CREATE OR REPLACE FUNCTION challenge_usuario_badges_guardar(
    p_challenge text,
    p_user_id   bigint,
    p_badges    bigint[]
) RETURNS boolean
LANGUAGE plpgsql
AS $$
DECLARE
    v_challenge_id bigint;
BEGIN
    SELECT cu.challenge_id INTO v_challenge_id
    FROM challenge_usuarios cu
    JOIN challenges c ON c.id = cu.challenge_id
    WHERE c.nombre = p_challenge
      AND cu.user_id = p_user_id
    FOR UPDATE OF cu;

    IF v_challenge_id IS NULL THEN
        RETURN false;
    END IF;

    DELETE FROM challenge_usuario_badges
    WHERE challenge_id = v_challenge_id
      AND user_id = p_user_id
      AND badge_id <> ALL (p_badges);

    INSERT INTO challenge_usuario_badges (challenge_id, user_id, badge_id)
    SELECT cb.challenge_id, p_user_id, cb.id
    FROM challenge_badges cb
    WHERE cb.challenge_id = v_challenge_id
      AND cb.id = ANY (p_badges)
    ON CONFLICT DO NOTHING;

    RETURN true;
END;
$$;
