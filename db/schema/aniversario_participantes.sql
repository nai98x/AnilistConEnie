-- Miembros que entraron al sitio del aniversario: solo de ellos se avisan cambios y salidas.
-- huella resume los datos que el sitio ya tiene (NULL si quedó algo sin sincronizar).
CREATE TABLE IF NOT EXISTS aniversario_participantes (
    user_id bigint PRIMARY KEY,
    huella  text
);
