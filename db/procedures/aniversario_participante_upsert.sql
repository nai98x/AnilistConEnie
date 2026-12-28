-- Registra a un participante del aniversario o actualiza su huella.
CREATE OR REPLACE FUNCTION aniversario_participante_upsert(
    p_user_id bigint,
    p_huella  text
) RETURNS void
LANGUAGE sql
AS $$
    INSERT INTO aniversario_participantes (user_id, huella)
    VALUES (p_user_id, p_huella)
    ON CONFLICT (user_id) DO UPDATE
        SET huella = EXCLUDED.huella;
$$;
