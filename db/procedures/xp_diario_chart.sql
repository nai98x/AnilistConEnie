-- Historial diario para el chart de un usuario: los últimos 366 días completos (día a día) y lo
-- anterior reducido a 1 registro por mes (el más temprano). La ventana cubre el período más largo
-- de los charts (365 días) sin depender del cambio de año.
-- "Hoy" es el de la hora de Argentina (no el timezone de la base).
-- La columna se devuelve como timestamp para mapear a UserDailyXp.Date (DateTime). Ordenado por fecha.
CREATE OR REPLACE FUNCTION xp_diario_chart(p_user_id bigint)
RETURNS TABLE(user_id bigint, "date" timestamp, xp bigint)
LANGUAGE sql
STABLE
AS $$
    SELECT user_id, fecha::timestamp, xp
    FROM xp_diario
    WHERE user_id = p_user_id
      AND fecha >= (now() AT TIME ZONE 'America/Argentina/Buenos_Aires')::date - 366
    UNION ALL
    SELECT user_id, fecha::timestamp, xp
    FROM (
        SELECT DISTINCT ON (date_trunc('month', fecha)) user_id, fecha, xp
        FROM xp_diario
        WHERE user_id = p_user_id
          AND fecha < (now() AT TIME ZONE 'America/Argentina/Buenos_Aires')::date - 366
        ORDER BY date_trunc('month', fecha), fecha
    ) viejos
    ORDER BY 2;
$$;
