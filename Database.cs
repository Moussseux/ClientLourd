using Microsoft.Data.Sqlite;

namespace HeinzGamerSav;

public static class Database
{
    private static string In(string[] values) =>
        string.Join(",", values.Select(v => $"'{v.Replace("'", "''")}'"));

    public static void Init(string dbPath)
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = dbPath, ForeignKeys = true }.ToString();
        using var c = new SqliteConnection(cs);
        c.Open();

        using var cmd = c.CreateCommand();
        cmd.CommandText = $@"
CREATE TABLE IF NOT EXISTS commandes (
    id          INTEGER PRIMARY KEY,
    user_id     INTEGER,
    prenom      TEXT NOT NULL DEFAULT '',
    nom         TEXT NOT NULL DEFAULT '',
    email       TEXT NOT NULL DEFAULT '',
    total       REAL NOT NULL DEFAULT 0,
    status      TEXT NOT NULL DEFAULT '',
    created_at  TEXT NOT NULL DEFAULT ''
);

CREATE TABLE IF NOT EXISTS commande_items (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    commande_id  INTEGER NOT NULL,
    jeu_id       INTEGER,
    titre        TEXT NOT NULL DEFAULT '',
    prix         REAL NOT NULL DEFAULT 0,
    quantite     INTEGER NOT NULL DEFAULT 1,
    FOREIGN KEY (commande_id) REFERENCES commandes(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS accounts (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    nom TEXT NOT NULL,
    email TEXT NOT NULL COLLATE NOCASE UNIQUE,
    password_hash TEXT NOT NULL,
    role TEXT NOT NULL DEFAULT 'Client',
    cree_le TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS tickets (
    id            INTEGER PRIMARY KEY AUTOINCREMENT,
    commande_id   INTEGER,
    client_nom    TEXT NOT NULL,
    client_email  TEXT NOT NULL,
    type          TEXT NOT NULL CHECK (type IN ({In(Constantes.Types)})),
    sujet         TEXT NOT NULL,
    statut        TEXT NOT NULL DEFAULT '{Constantes.Ouvert}' CHECK (statut IN ({In(Constantes.Statuts)})),
    priorite      TEXT NOT NULL DEFAULT 'Normale' CHECK (priorite IN ({In(Constantes.Priorites)})),
    agent         TEXT,
    cree_le       TEXT NOT NULL DEFAULT (datetime('now')),
    maj_le        TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS messages (
    id            INTEGER PRIMARY KEY AUTOINCREMENT,
    ticket_id     INTEGER NOT NULL,
    auteur        TEXT NOT NULL,
    role          TEXT NOT NULL CHECK (role IN ({In(Constantes.Roles)})),
    contenu       TEXT NOT NULL,
    date_message  TEXT NOT NULL DEFAULT (datetime('now')),
    FOREIGN KEY (ticket_id) REFERENCES tickets(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_tickets_statut   ON tickets(statut);
CREATE INDEX IF NOT EXISTS idx_tickets_email    ON tickets(client_email);
CREATE INDEX IF NOT EXISTS idx_tickets_commande ON tickets(commande_id);
CREATE INDEX IF NOT EXISTS idx_messages_ticket  ON messages(ticket_id);
CREATE INDEX IF NOT EXISTS idx_items_commande   ON commande_items(commande_id);
";
        cmd.ExecuteNonQuery();
    }
}
