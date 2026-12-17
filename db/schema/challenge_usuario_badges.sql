-- Badges que obtuvo cada usuario al completar un challenge. Cuelga del completado (challenge, usuario) y
-- el badge tiene que ser del mismo challenge. Quitar el badge del challenge o el completado se lleva la fila.
CREATE TABLE IF NOT EXISTS challenge_usuario_badges (
    challenge_id bigint NOT NULL,
    user_id      bigint NOT NULL,
    badge_id     bigint NOT NULL,
    PRIMARY KEY (challenge_id, user_id, badge_id),
    FOREIGN KEY (challenge_id, user_id) REFERENCES challenge_usuarios (challenge_id, user_id) ON DELETE CASCADE,
    FOREIGN KEY (challenge_id, badge_id) REFERENCES challenge_badges (challenge_id, id) ON DELETE CASCADE
);
