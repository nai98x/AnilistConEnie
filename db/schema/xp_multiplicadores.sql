-- Multiplicadores temporales de la XP por mensaje, entre dos instantes [desde, hasta). Lo que excede a
-- la XP normal del mensaje se acredita en la categoría "otros". Si se superponen, rige el mayor.
-- Solo alcanzan a los miembros de rango Tama o superior con la antigüedad mínima en el server.
CREATE TABLE IF NOT EXISTS xp_multiplicadores (
    id            bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    multiplicador numeric(5,2) NOT NULL CHECK (multiplicador > 1),
    desde         timestamptz  NOT NULL,
    hasta         timestamptz  NOT NULL,
    CHECK (hasta > desde)
);

CREATE INDEX IF NOT EXISTS ix_xp_multiplicadores_hasta ON xp_multiplicadores (hasta);
