-- A save directory owns one checkpoint and one independently repairable chronicle.
CREATE TABLE storage_format (
    singleton boolean PRIMARY KEY DEFAULT true CHECK (singleton),
    edition integer NOT NULL
);
INSERT INTO storage_format (edition) VALUES (1);

CREATE TABLE campaign (
    singleton boolean PRIMARY KEY DEFAULT true CHECK (singleton),
    attempt uuid NOT NULL UNIQUE,
    kind text NOT NULL CHECK (kind IN ('solo', 'party', 'network')),
    version integer NOT NULL,
    revision integer NOT NULL,
    seed integer NOT NULL,
    party_size smallint NOT NULL CHECK (party_size BETWEEN 1 AND 4),
    history_length integer CHECK (history_length BETWEEN 0 AND 16384),
    mode text,
    challenge text,
    CHECK ((history_length IS NULL) = (kind = 'network')),
    CHECK ((mode IS NOT NULL AND challenge IS NOT NULL) = (kind = 'solo'))
);

CREATE TABLE hero (
    attempt uuid NOT NULL REFERENCES campaign(attempt) ON DELETE CASCADE,
    seat smallint PRIMARY KEY CHECK (seat BETWEEN 0 AND 3),
    name text NOT NULL,
    class text NOT NULL
);

CREATE TABLE network_owner (
    attempt uuid PRIMARY KEY REFERENCES campaign(attempt) ON DELETE CASCADE,
    format integer NOT NULL,
    generation integer NOT NULL CHECK (generation > 0),
    host smallint NOT NULL REFERENCES hero(seat) ON DELETE CASCADE,
    status text NOT NULL CHECK (status IN ('Active','Waiting','Transferred')),
    transfer jsonb,
    revision integer NOT NULL CHECK (revision >= 0),
    digest text NOT NULL CHECK (length(digest) = 64)
);

CREATE TABLE network_commit (
    attempt uuid NOT NULL REFERENCES network_owner(attempt) ON DELETE CASCADE,
    revision integer PRIMARY KEY CHECK (revision > 0),
    seat smallint NOT NULL REFERENCES hero(seat) ON DELETE CASCADE,
    request_id uuid NOT NULL,
    action_id text NOT NULL,
    UNIQUE (seat, request_id)
);

-- Preserve the discriminator order in each polymorphic event (Postgres json,
-- not jsonb). Requests and their final votes are committed together.
CREATE TABLE decision (
    attempt uuid NOT NULL REFERENCES campaign(attempt) ON DELETE CASCADE,
    position integer NOT NULL CHECK (position BETWEEN 1 AND 16384),
    revision integer REFERENCES network_commit(revision) ON DELETE CASCADE,
    payload json NOT NULL CHECK (json_typeof(payload) = 'object'),
    UNIQUE NULLS NOT DISTINCT (revision, position)
);
