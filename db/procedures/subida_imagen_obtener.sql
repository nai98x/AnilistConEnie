-- Subidas de imágenes de un usuario en su último día con subidas. Sin filas si nunca subió.
CREATE OR REPLACE FUNCTION subida_imagen_obtener(p_user_id bigint)
RETURNS SETOF subidas_imagen
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM subidas_imagen WHERE user_id = p_user_id;
$$;
