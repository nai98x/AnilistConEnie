-- Mensajes destacados que no están publicados en p_canal_id, del más viejo al más nuevo.
CREATE OR REPLACE FUNCTION starboard_pendientes(p_canal_id bigint)
RETURNS SETOF starboard
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM starboard WHERE starboard_canal_id <> p_canal_id ORDER BY mensaje_id;
$$;
