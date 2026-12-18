-- Crea un evento grinch y devuelve su id.
CREATE OR REPLACE FUNCTION grinch_evento_crear(
    p_multiplicador numeric,
    p_desde         date,
    p_hasta         date
) RETURNS bigint
LANGUAGE sql
AS $$
    INSERT INTO grinch_eventos (multiplicador, desde, hasta)
    VALUES (p_multiplicador, p_desde, p_hasta)
    RETURNING id;
$$;
