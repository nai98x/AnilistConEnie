-- Todos los nicknames permanentes.
CREATE OR REPLACE FUNCTION nickname_permanente_lista()
RETURNS SETOF nicknames_permanentes
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM nicknames_permanentes;
$$;
