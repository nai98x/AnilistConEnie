-- Registros de XP de cada usuario más cercanos a una fecha: el último con fecha <= p_fecha y el primero
-- posterior (NULL si no hay). El historial anterior al 10/6/2024 son capturas sueltas y no un registro
-- por día, así que quien consume esto decide con las dos fechas si alguno sirve.
CREATE OR REPLACE FUNCTION xp_diario_vecinos(p_fecha date)
RETURNS TABLE(user_id bigint, fecha_previa timestamp, xp_previa bigint, fecha_siguiente timestamp, xp_siguiente bigint)
LANGUAGE sql
STABLE
AS $$
    SELECT u.user_id, p.fecha::timestamp, p.xp, s.fecha::timestamp, s.xp
    FROM usuarios u
    LEFT JOIN LATERAL (
        SELECT x.fecha, x.xp
        FROM xp_diario x
        WHERE x.user_id = u.user_id AND x.fecha <= p_fecha
        ORDER BY x.fecha DESC
        LIMIT 1
    ) p ON true
    LEFT JOIN LATERAL (
        SELECT x.fecha, x.xp
        FROM xp_diario x
        WHERE x.user_id = u.user_id AND x.fecha > p_fecha
        ORDER BY x.fecha
        LIMIT 1
    ) s ON true
    WHERE p.fecha IS NOT NULL OR s.fecha IS NOT NULL;
$$;
