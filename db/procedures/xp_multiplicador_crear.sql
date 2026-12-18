-- Crea un multiplicador de XP por mensaje y devuelve su id.
CREATE OR REPLACE FUNCTION xp_multiplicador_crear(
    p_multiplicador numeric,
    p_desde         timestamptz,
    p_hasta         timestamptz
) RETURNS bigint
LANGUAGE sql
AS $$
    INSERT INTO xp_multiplicadores (multiplicador, desde, hasta)
    VALUES (p_multiplicador, p_desde, p_hasta)
    RETURNING id;
$$;
