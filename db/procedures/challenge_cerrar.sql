-- Marca el challenge como no disponible (lo usa la tarea diaria al vencer).
CREATE OR REPLACE FUNCTION challenge_cerrar(p_id bigint)
RETURNS void
LANGUAGE sql
AS $$
    UPDATE challenges SET disponible = false WHERE id = p_id;
$$;
