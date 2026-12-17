-- Quita un badge (por nombre) de un challenge (por nombre). Devuelve si existía.
CREATE OR REPLACE FUNCTION challenge_badge_quitar(
    p_challenge text,
    p_nombre    text
) RETURNS boolean
LANGUAGE sql
AS $$
    WITH borrado AS (
        DELETE FROM challenge_badges cb
        USING challenges c
        WHERE c.id = cb.challenge_id
          AND c.nombre = p_challenge
          AND cb.nombre = p_nombre
        RETURNING cb.id
    )
    SELECT EXISTS (SELECT 1 FROM borrado);
$$;
