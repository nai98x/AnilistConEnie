-- Categorías en las que se agrupan los challenges. orden define cómo se listan.
CREATE TABLE IF NOT EXISTS challenge_categorias (
    id     bigint  GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre text    NOT NULL UNIQUE,
    orden  integer NOT NULL
);
