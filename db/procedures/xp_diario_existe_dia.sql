-- ¿Ya hay historial de XP de ese día? (para no repetir el snapshot diario en un arranque).
CREATE OR REPLACE FUNCTION xp_diario_existe_dia(p_fecha date)
RETURNS boolean
LANGUAGE sql
STABLE
AS $$
    SELECT EXISTS(SELECT 1 FROM xp_diario WHERE fecha = p_fecha);
$$;
