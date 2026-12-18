-- Grinches de días anteriores a p_fecha a los que todavía no se les devolvió el nickname ni sacó el rol.
CREATE OR REPLACE FUNCTION grinch_pendientes(p_fecha date)
RETURNS TABLE (fecha date, evento_id bigint, user_id bigint, nickname_anterior text, finalizado boolean, multiplicador numeric)
LANGUAGE sql
STABLE
AS $$
    SELECT g.fecha, g.evento_id, g.user_id, g.nickname_anterior, g.finalizado, e.multiplicador
    FROM grinches g
    JOIN grinch_eventos e ON e.id = g.evento_id
    WHERE g.fecha < p_fecha AND NOT g.finalizado
    ORDER BY g.fecha;
$$;
