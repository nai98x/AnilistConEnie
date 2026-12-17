-- Categorías de challenges, en el orden en que se muestran.
CREATE OR REPLACE FUNCTION challenge_categoria_lista()
RETURNS TABLE(id bigint, nombre text, orden integer)
LANGUAGE sql
STABLE
AS $$
    SELECT id, nombre, orden FROM challenge_categorias ORDER BY orden, nombre;
$$;
