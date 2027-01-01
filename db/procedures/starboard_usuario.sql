-- Mensajes destacados de un usuario, del que más estrellas tiene al que menos.
CREATE OR REPLACE FUNCTION starboard_usuario(p_autor_id bigint)
RETURNS SETOF starboard
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM starboard WHERE autor_id = p_autor_id ORDER BY estrellas DESC, mensaje_id;
$$;
