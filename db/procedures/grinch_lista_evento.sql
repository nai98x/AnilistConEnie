-- Los grinches ya elegidos en un evento, en orden de fecha.
CREATE OR REPLACE FUNCTION grinch_lista_evento(p_evento_id bigint)
RETURNS TABLE (fecha date, evento_id bigint, user_id bigint, nickname_anterior text, finalizado boolean, multiplicador numeric)
LANGUAGE sql
STABLE
AS $$
    SELECT g.fecha, g.evento_id, g.user_id, g.nickname_anterior, g.finalizado, e.multiplicador
    FROM grinches g
    JOIN grinch_eventos e ON e.id = g.evento_id
    WHERE g.evento_id = p_evento_id
    ORDER BY g.fecha;
$$;
