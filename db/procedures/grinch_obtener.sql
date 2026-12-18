-- El grinch de un día, con el multiplicador de su evento. Sin filas si ese día no hay grinch.
CREATE OR REPLACE FUNCTION grinch_obtener(p_fecha date)
RETURNS TABLE (fecha date, evento_id bigint, user_id bigint, nickname_anterior text, finalizado boolean, multiplicador numeric)
LANGUAGE sql
STABLE
AS $$
    SELECT g.fecha, g.evento_id, g.user_id, g.nickname_anterior, g.finalizado, e.multiplicador
    FROM grinches g
    JOIN grinch_eventos e ON e.id = g.evento_id
    WHERE g.fecha = p_fecha;
$$;
