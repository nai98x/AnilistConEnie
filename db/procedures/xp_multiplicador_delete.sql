-- Borra un multiplicador por id. Devuelve true si existía (y se borró), false si no había nada.
CREATE OR REPLACE FUNCTION xp_multiplicador_delete(p_id bigint)
RETURNS boolean
LANGUAGE sql
AS $$
    DELETE FROM xp_multiplicadores WHERE id = p_id RETURNING true;
$$;
