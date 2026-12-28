-- Todos los participantes del aniversario.
CREATE OR REPLACE FUNCTION aniversario_participante_lista()
RETURNS SETOF aniversario_participantes
LANGUAGE sql
STABLE
AS $$
    SELECT * FROM aniversario_participantes;
$$;
