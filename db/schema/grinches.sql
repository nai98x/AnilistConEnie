-- Grinch elegido para cada día. Nadie repite dentro de un mismo evento. nickname_anterior es el que
-- tenía antes de ser grinch (NULL si no tenía) y se le devuelve al terminar el día; finalizado indica
-- que ya se le devolvió y se le sacó el rol. Requiere grinch_eventos.
CREATE TABLE IF NOT EXISTS grinches (
    fecha             date    PRIMARY KEY,
    evento_id         bigint  NOT NULL REFERENCES grinch_eventos (id) ON DELETE CASCADE,
    user_id           bigint  NOT NULL REFERENCES usuarios (user_id),
    nickname_anterior text    NULL,
    finalizado        boolean NOT NULL DEFAULT false,
    UNIQUE (evento_id, user_id)
);
