-- Fuerza el nickname de un usuario. Si ya tenía uno forzado, lo reemplaza pero conserva el
-- nickname_anterior original (el que se recibe sería el forzado).
CREATE OR REPLACE FUNCTION nickname_permanente_upsert(
    p_user_id           bigint,
    p_nickname          text,
    p_nickname_anterior text
) RETURNS void
LANGUAGE sql
AS $$
    INSERT INTO nicknames_permanentes (user_id, nickname, nickname_anterior)
    VALUES (p_user_id, p_nickname, p_nickname_anterior)
    ON CONFLICT (user_id) DO UPDATE
        SET nickname = EXCLUDED.nickname;
$$;
