-- Eventos grinch que no terminaron antes de p_desde (en curso y futuros), en orden de inicio.
CREATE OR REPLACE FUNCTION grinch_evento_lista(p_desde date)
RETURNS SETOF grinch_eventos
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM grinch_eventos WHERE hasta >= p_desde ORDER BY desde, id;
$$;
