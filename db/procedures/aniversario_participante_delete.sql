-- Quita a un participante del aniversario.
CREATE OR REPLACE FUNCTION aniversario_participante_delete(p_user_id bigint)
RETURNS void
LANGUAGE sql
AS $$
    DELETE FROM aniversario_participantes WHERE user_id = p_user_id;
$$;
