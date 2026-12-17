-- Todos los challenges del servidor (maestro).
CREATE OR REPLACE FUNCTION challenge_lista()
RETURNS TABLE(id bigint, nombre text, link text, disponible boolean, vencimiento timestamptz, max_completados integer, categoria_id bigint)
LANGUAGE sql
STABLE
AS $$
    SELECT id, nombre, link, disponible, vencimiento, max_completados, categoria_id FROM challenges;
$$;
