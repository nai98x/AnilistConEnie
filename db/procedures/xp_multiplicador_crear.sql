-- Crea un multiplicador de XP por mensaje y devuelve su id. Con p_user_id NULL es general; si no, es
-- una promoción solo para ese usuario.
CREATE OR REPLACE FUNCTION xp_multiplicador_crear(
    p_multiplicador numeric,
    p_desde         timestamptz,
    p_hasta         timestamptz,
    p_user_id       bigint DEFAULT NULL
) RETURNS bigint
LANGUAGE sql
AS $$
    SELECT usuario_asegurar(p_user_id) WHERE p_user_id IS NOT NULL;

    INSERT INTO xp_multiplicadores (multiplicador, desde, hasta, user_id)
    VALUES (p_multiplicador, p_desde, p_hasta, p_user_id)
    RETURNING id;
$$;
