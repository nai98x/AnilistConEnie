-- Quita el nickname permanente de un usuario. Devuelve la fila borrada (0 filas si no tenía), para
-- poder restablecerle el nickname anterior.
CREATE OR REPLACE FUNCTION nickname_permanente_delete(p_user_id bigint)
RETURNS SETOF nicknames_permanentes
LANGUAGE sql
AS $$
    DELETE FROM nicknames_permanentes WHERE user_id = p_user_id RETURNING *;
$$;
