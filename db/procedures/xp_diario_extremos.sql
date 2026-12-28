-- Primer y último registro del historial diario de cada usuario (para el promedio de XP por día de
-- todo el servidor en una sola consulta). Las fechas se devuelven como timestamp para mapear a DateTime.
CREATE OR REPLACE FUNCTION xp_diario_extremos()
RETURNS TABLE(user_id bigint, primera_fecha timestamp, primer_xp bigint, ultima_fecha timestamp, ultimo_xp bigint)
LANGUAGE sql
STABLE
AS $$
    SELECT u.user_id, p.fecha::timestamp, p.xp, l.fecha::timestamp, l.xp
    FROM usuarios u
    CROSS JOIN LATERAL (
        SELECT x.fecha, x.xp
        FROM xp_diario x
        WHERE x.user_id = u.user_id
        ORDER BY x.fecha
        LIMIT 1
    ) p
    CROSS JOIN LATERAL (
        SELECT x.fecha, x.xp
        FROM xp_diario x
        WHERE x.user_id = u.user_id
        ORDER BY x.fecha DESC
        LIMIT 1
    ) l;
$$;
