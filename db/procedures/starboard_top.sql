-- Los p_limite mensajes con más estrellas; p_anio (en hora de Argentina) es opcional.
CREATE OR REPLACE FUNCTION starboard_top(p_anio integer, p_limite integer)
RETURNS SETOF starboard
LANGUAGE sql
STABLE
AS $$
    SELECT *
    FROM starboard
    WHERE p_anio IS NULL
       OR extract(year FROM fecha AT TIME ZONE 'America/Argentina/Buenos_Aires') = p_anio
    ORDER BY estrellas DESC, mensaje_id
    LIMIT p_limite;
$$;
