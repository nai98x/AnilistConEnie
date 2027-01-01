-- Mensaje destacado por el id del mensaje original (0 o 1 fila).
CREATE OR REPLACE FUNCTION starboard_obtener(p_mensaje_id bigint)
RETURNS SETOF starboard
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM starboard WHERE mensaje_id = p_mensaje_id;
$$;
