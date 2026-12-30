-- Límites de /fun subirimagen por usuario (efímero, sin FK): subidas hechas en dia (hora de Argentina) y
-- desde cuándo puede volver a subir. Una fila por usuario: al cambiar el día se pisa.
CREATE TABLE IF NOT EXISTS subidas_imagen (
    user_id           bigint      PRIMARY KEY,
    dia               date        NOT NULL,
    cantidad          integer     NOT NULL,
    proxima_permitida timestamptz NOT NULL
);
