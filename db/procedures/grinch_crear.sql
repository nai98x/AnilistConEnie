-- Registra el grinch de un día. Devuelve false si ese día ya tenía grinch (no lo pisa).
CREATE OR REPLACE FUNCTION grinch_crear(
    p_fecha             date,
    p_evento_id         bigint,
    p_user_id           bigint,
    p_nickname_anterior text
) RETURNS boolean
LANGUAGE sql
AS $$
    WITH insertado AS (
        INSERT INTO grinches (fecha, evento_id, user_id, nickname_anterior)
        VALUES (p_fecha, p_evento_id, p_user_id, p_nickname_anterior)
        ON CONFLICT (fecha) DO NOTHING
        RETURNING true
    )
    SELECT EXISTS (SELECT 1 FROM insertado);
$$;
