-- Marca el grinch de un día como finalizado (nickname devuelto y rol sacado).
CREATE OR REPLACE FUNCTION grinch_finalizar(p_fecha date)
RETURNS void
LANGUAGE sql
AS $$
    UPDATE grinches SET finalizado = true WHERE fecha = p_fecha;
$$;
