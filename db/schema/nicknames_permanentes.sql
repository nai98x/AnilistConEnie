-- Miembros a los que se les fuerza un nickname. nickname_anterior es el que tenían antes de forzárselo
-- (NULL si no tenían) y se les devuelve al quitarlo.
CREATE TABLE IF NOT EXISTS nicknames_permanentes (
    user_id           bigint PRIMARY KEY,
    nickname          text   NOT NULL,
    nickname_anterior text   NULL
);
