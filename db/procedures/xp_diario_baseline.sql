-- Baseline de XP por usuario para los tops parciales: el registro más reciente de cada usuario
-- con fecha <= p_fecha. El snapshot diario se toma a las 00:00 ART con la fecha del día que
-- empieza, así que el registro de fecha D es el acumulado al inicio del día D.
CREATE OR REPLACE FUNCTION xp_diario_baseline(p_fecha date)
RETURNS TABLE(user_id bigint, "date" timestamp, xp bigint)
LANGUAGE sql
STABLE
AS $$
    SELECT u.user_id, d.fecha::timestamp, d.xp
    FROM usuarios u
    CROSS JOIN LATERAL (
        SELECT x.fecha, x.xp
        FROM xp_diario x
        WHERE x.user_id = u.user_id AND x.fecha <= p_fecha
        ORDER BY x.fecha DESC
        LIMIT 1
    ) d;
$$;
