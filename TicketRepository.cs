using System.Globalization;
using Microsoft.Data.Sqlite;

namespace HeinzGamerSav;

public sealed class TicketRepository
{
    private readonly string _cs;

    public TicketRepository(string dbPath)
    {
        _cs = new SqliteConnectionStringBuilder { DataSource = dbPath, ForeignKeys = true }.ToString();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_cs);
        c.Open();
        return c;
    }

    // ---------- helpers ----------

    private static DateTime Dt(string s) =>
        DateTime.SpecifyKind(
            DateTime.ParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            DateTimeKind.Utc).ToLocalTime();

    private static int Exec(SqliteConnection c, SqliteTransaction? tx, string sql,
                            params (string Name, object? Value)[] ps)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        return cmd.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection c, SqliteTransaction? tx, string sql,
                                  params (string Name, object? Value)[] ps)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        var r = cmd.ExecuteScalar();
        return r is DBNull ? null : r;
    }

    private const string TicketCols =
        "id, commande_id, client_nom, client_email, type, sujet, statut, priorite, agent, cree_le, maj_le";

    private static Ticket MapTicket(SqliteDataReader r) => new(
        r.GetInt64(0),
        r.IsDBNull(1) ? null : r.GetInt64(1),
        r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5),
        r.GetString(6), r.GetString(7),
        r.IsDBNull(8) ? null : r.GetString(8),
        Dt(r.GetString(9)), Dt(r.GetString(10)));

    // ---------- tickets ----------

    public long CreerTicket(long? commandeId, string nom, string email, string type,
                            string sujet, string priorite, string premierMessage)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();

        Exec(c, tx,
            @"INSERT INTO tickets (commande_id, client_nom, client_email, type, sujet, priorite)
              VALUES (@cmd, @nom, @email, @type, @sujet, @prio)",
            ("@cmd", commandeId), ("@nom", nom), ("@email", email),
            ("@type", type), ("@sujet", sujet), ("@prio", priorite));

        var id = (long)Scalar(c, tx, "SELECT last_insert_rowid()")!;

        Exec(c, tx,
            "INSERT INTO messages (ticket_id, auteur, role, contenu) VALUES (@t, @a, 'Client', @m)",
            ("@t", id), ("@a", nom), ("@m", premierMessage));

        tx.Commit();
        return id;
    }

    public Ticket? Obtenir(long id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT {TicketCols} FROM tickets WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapTicket(r) : null;
    }

    public List<Ticket> Lister(string? statut = null, string? recherche = null)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();

        var where = new List<string>();
        if (statut != null)
        {
            where.Add("statut = @statut");
            cmd.Parameters.AddWithValue("@statut", statut);
        }
        if (!string.IsNullOrWhiteSpace(recherche))
        {
            var q = recherche.Trim();
            where.Add(@"(client_email LIKE @like OR client_nom LIKE @like OR sujet LIKE @like
                         OR CAST(commande_id AS TEXT) = @exact OR CAST(id AS TEXT) = @exact)");
            cmd.Parameters.AddWithValue("@like", $"%{q}%");
            cmd.Parameters.AddWithValue("@exact", q.TrimStart('#'));
        }

        cmd.CommandText =
            $"SELECT {TicketCols} FROM tickets" +
            (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "") +
            @" ORDER BY CASE priorite WHEN 'Urgente' THEN 0 WHEN 'Haute' THEN 1 WHEN 'Normale' THEN 2 ELSE 3 END,
                        maj_le DESC";

        var list = new List<Ticket>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(MapTicket(r));
        return list;
    }

    public List<Message> Messages(long ticketId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText =
            @"SELECT id, ticket_id, auteur, role, contenu, date_message
              FROM messages WHERE ticket_id = @t ORDER BY id";
        cmd.Parameters.AddWithValue("@t", ticketId);

        var list = new List<Message>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new Message(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3),
                                 r.GetString(4), Dt(r.GetString(5))));
        return list;
    }

    // Un message client rouvre un ticket « en attente client » ou « résolu » ;
    // une première réponse d'agent fait passer « ouvert » à « en cours ».
    public void AjouterMessage(long ticketId, string auteur, string role, string contenu)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();

        Exec(c, tx,
            "INSERT INTO messages (ticket_id, auteur, role, contenu) VALUES (@t, @a, @r, @m)",
            ("@t", ticketId), ("@a", auteur), ("@r", role), ("@m", contenu));

        Exec(c, tx,
            $@"UPDATE tickets SET
                 maj_le = datetime('now'),
                 statut = CASE
                    WHEN @r = 'Client' AND statut IN ('{Constantes.AttenteClient}', '{Constantes.Resolu}') THEN '{Constantes.EnCours}'
                    WHEN @r = 'Agent'  AND statut = '{Constantes.Ouvert}' THEN '{Constantes.EnCours}'
                    ELSE statut END
               WHERE id = @t",
            ("@r", role), ("@t", ticketId));

        tx.Commit();
    }

    public void ChangerStatut(long ticketId, string nouveau)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();

        var ancien = (string?)Scalar(c, tx, "SELECT statut FROM tickets WHERE id = @t", ("@t", ticketId));
        if (ancien == null || ancien == nouveau) return;

        Exec(c, tx, "UPDATE tickets SET statut = @s, maj_le = datetime('now') WHERE id = @t",
             ("@s", nouveau), ("@t", ticketId));
        Exec(c, tx,
             "INSERT INTO messages (ticket_id, auteur, role, contenu) VALUES (@t, 'Système', 'Systeme', @m)",
             ("@t", ticketId), ("@m", $"Statut : {ancien} → {nouveau}"));

        tx.Commit();
    }

    public void ChangerPriorite(long ticketId, string priorite)
    {
        using var c = Open();
        Exec(c, null, "UPDATE tickets SET priorite = @p, maj_le = datetime('now') WHERE id = @t",
             ("@p", priorite), ("@t", ticketId));
    }

    public void Assigner(long ticketId, string? agent)
    {
        using var c = Open();
        Exec(c, null, "UPDATE tickets SET agent = @a, maj_le = datetime('now') WHERE id = @t",
             ("@a", string.IsNullOrWhiteSpace(agent) ? null : agent.Trim()), ("@t", ticketId));
    }

    // ---------- statistiques ----------

    public int Total()
    {
        using var c = Open();
        return Convert.ToInt32(Scalar(c, null, "SELECT COUNT(*) FROM tickets"));
    }

    public List<(string Libelle, int Nombre)> CompterPar(string colonne)
    {
        var col = colonne switch
        {
            "statut" => "statut",
            "type" => "type",
            "priorite" => "priorite",
            _ => throw new ArgumentException("Colonne non autorisée", nameof(colonne))
        };

        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT {col}, COUNT(*) FROM tickets GROUP BY {col} ORDER BY COUNT(*) DESC";

        var list = new List<(string, int)>();
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetString(0), r.GetInt32(1)));
        return list;
    }

    public int OuvertsDepuis(int jours)
    {
        using var c = Open();
        return Convert.ToInt32(Scalar(c, null,
            $@"SELECT COUNT(*) FROM tickets
               WHERE statut NOT IN ('{Constantes.Resolu}', '{Constantes.Ferme}')
                 AND cree_le < datetime('now', @d)",
            ("@d", $"-{jours} day")));
    }

    // ---------- commandes du site (copie locale) ----------

    public CommandeInfo? TrouverCommande(long id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText =
            "SELECT id, prenom, nom, email, total, status, created_at FROM commandes WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new CommandeInfo(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3),
                                (decimal)r.GetDouble(4), r.GetString(5), r.GetString(6));
    }

    public List<ItemCommande> Items(long commandeId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText =
            "SELECT commande_id, jeu_id, titre, prix, quantite FROM commande_items WHERE commande_id = @id";
        cmd.Parameters.AddWithValue("@id", commandeId);

        var list = new List<ItemCommande>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new ItemCommande(r.GetInt64(0), r.IsDBNull(1) ? null : r.GetInt64(1),
                                      r.GetString(2), (decimal)r.GetDouble(3), r.GetInt32(4)));
        return list;
    }

    public int ImporterCommandes(IEnumerable<CommandeInfo> commandes)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        var n = 0;
        foreach (var o in commandes)
        {
            Exec(c, tx,
                @"INSERT INTO commandes (id, prenom, nom, email, total, status, created_at)
                  VALUES (@id, @p, @n, @e, @t, @s, @d)
                  ON CONFLICT(id) DO UPDATE SET
                    prenom = excluded.prenom, nom = excluded.nom, email = excluded.email,
                    total = excluded.total, status = excluded.status, created_at = excluded.created_at",
                ("@id", o.Id), ("@p", o.Prenom), ("@n", o.Nom), ("@e", o.Email),
                ("@t", (double)o.Total), ("@s", o.Status), ("@d", o.CreatedAt));
            n++;
        }
        tx.Commit();
        return n;
    }

    // Remplace les lignes des commandes concernées (ré-import sans doublons).
    // Les lignes dont la commande n'a pas été importée sont ignorées (clé étrangère).
    public int ImporterItems(IEnumerable<ItemCommande> items)
    {
        var liste = items.ToList();
        using var c = Open();
        using var tx = c.BeginTransaction();

        foreach (var id in liste.Select(i => i.CommandeId).Distinct())
            Exec(c, tx, "DELETE FROM commande_items WHERE commande_id = @id", ("@id", id));

        var n = 0;
        foreach (var i in liste)
        {
            var existe = Scalar(c, tx, "SELECT 1 FROM commandes WHERE id = @id", ("@id", i.CommandeId));
            if (existe == null) continue;
            Exec(c, tx,
                @"INSERT INTO commande_items (commande_id, jeu_id, titre, prix, quantite)
                  VALUES (@c, @j, @t, @p, @q)",
                ("@c", i.CommandeId), ("@j", i.JeuId), ("@t", i.Titre),
                ("@p", (double)i.Prix), ("@q", i.Quantite));
            n++;
        }
        tx.Commit();
        return n;
    }
}
