-- Multiplicadores temporales de la XP por mensaje, entre dos instantes [desde, hasta). Lo que excede a
-- la XP normal del mensaje se acredita en la categoría "otros". El general y la
-- promoción del usuario se multiplican entre sí; entre varios del mismo tipo rige el mayor.
-- Con user_id NULL son generales: alcanzan a los miembros de rango Tama o superior con la antigüedad
-- mínima en el server. Con user_id son una promoción solo para ese usuario, sin esos requisitos.
-- Requiere usuarios.
CREATE TABLE IF NOT EXISTS xp_multiplicadores (
    id            bigint       GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    multiplicador numeric(5,2) NOT NULL CHECK (multiplicador > 1),
    desde         timestamptz  NOT NULL,
    hasta         timestamptz  NOT NULL,
    user_id       bigint       NULL REFERENCES usuarios (user_id),
    CHECK (hasta > desde)
);

CREATE INDEX IF NOT EXISTS ix_xp_multiplicadores_hasta ON xp_multiplicadores (hasta);
