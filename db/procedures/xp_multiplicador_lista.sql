-- Multiplicadores que no terminaron antes de p_desde (vigentes y futuros), en orden de inicio.
CREATE OR REPLACE FUNCTION xp_multiplicador_lista(p_desde timestamptz)
RETURNS SETOF xp_multiplicadores
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM xp_multiplicadores WHERE hasta > p_desde ORDER BY desde, id;
$$;
