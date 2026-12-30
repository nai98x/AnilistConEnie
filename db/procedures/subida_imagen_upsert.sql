-- Crea o actualiza las subidas de imágenes de un usuario.
CREATE OR REPLACE FUNCTION subida_imagen_upsert(
    p_user_id           bigint,
    p_dia               date,
    p_cantidad          integer,
    p_proxima_permitida timestamptz
) RETURNS void
LANGUAGE sql
AS $$
    INSERT INTO subidas_imagen (user_id, dia, cantidad, proxima_permitida)
    VALUES (p_user_id, p_dia, p_cantidad, p_proxima_permitida)
    ON CONFLICT (user_id) DO UPDATE
        SET dia = EXCLUDED.dia,
            cantidad = EXCLUDED.cantidad,
            proxima_permitida = EXCLUDED.proxima_permitida;
$$;
