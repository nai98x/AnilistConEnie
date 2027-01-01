-- Estrellas y mensajes destacados que juntó cada autor.
CREATE OR REPLACE FUNCTION starboard_ranking()
RETURNS TABLE (autor_id bigint, estrellas integer, mensajes integer)
LANGUAGE sql
STABLE
AS $$
    SELECT s.autor_id, sum(s.estrellas)::integer, count(*)::integer
    FROM starboard s
    GROUP BY s.autor_id;
$$;
