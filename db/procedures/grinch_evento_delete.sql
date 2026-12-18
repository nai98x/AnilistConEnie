-- Borra un evento grinch (y sus grinches, por cascada). Devuelve true si existía, false si no.
CREATE OR REPLACE FUNCTION grinch_evento_delete(p_id bigint)
RETURNS boolean
LANGUAGE sql
AS $$
    DELETE FROM grinch_eventos WHERE id = p_id RETURNING true;
$$;
