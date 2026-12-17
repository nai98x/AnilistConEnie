-- Usuarios que completaron un challenge (por nombre) y no tienen ningún badge de él registrado, en el
-- orden en que lo completaron. Incluye a los que ya no están en el server.
CREATE OR REPLACE FUNCTION challenge_usuarios_sin_badges(p_challenge text)
RETURNS TABLE(user_id bigint, anilist_url text, completados integer)
LANGUAGE sql
STABLE
AS $$
    SELECT cu.user_id, u.anilist_url, cu.completados
    FROM challenge_usuarios cu
    JOIN challenges c ON c.id = cu.challenge_id
    JOIN usuarios u ON u.user_id = cu.user_id
    WHERE c.nombre = p_challenge
      AND NOT EXISTS (
          SELECT 1 FROM challenge_usuario_badges cub
          WHERE cub.challenge_id = cu.challenge_id AND cub.user_id = cu.user_id
      )
    ORDER BY cu.fecha, cu.user_id;
$$;
