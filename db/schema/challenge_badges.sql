-- Badges (placas) que otorga un challenge. Un challenge puede dar n badges; el nombre identifica al
-- badge dentro de su challenge. El orden de carga (id) es el orden en que se muestran.
CREATE TABLE IF NOT EXISTS challenge_badges (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    challenge_id bigint NOT NULL REFERENCES challenges (id) ON DELETE CASCADE,
    nombre       text   NOT NULL,
    url          text   NOT NULL,
    UNIQUE (challenge_id, nombre)
);
