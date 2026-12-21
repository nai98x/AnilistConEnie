-- Eventos grinch: cada día de [desde, hasta] (días de Argentina, ambos incluidos) se elige un grinch
-- entre los que más escribieron el día anterior y cumplen lo que pide xp_multiplicadores (rango y
-- antigüedad). Su multiplicador de XP por mensaje reemplaza al de xp_multiplicadores durante su día.
-- No puede haber dos eventos el mismo día (se valida al crearlos).
CREATE TABLE IF NOT EXISTS grinch_eventos (
    id            bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    multiplicador numeric(5,2) NOT NULL CHECK (multiplicador > 1),
    desde         date         NOT NULL,
    hasta         date         NOT NULL,
    CHECK (hasta >= desde)
);

CREATE INDEX IF NOT EXISTS ix_grinch_eventos_hasta ON grinch_eventos (hasta);
