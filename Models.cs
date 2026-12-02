namespace HeinzGamerSav;

public static class Constantes
{
    public const string Ouvert = "Ouvert",
                        EnCours = "En cours",
                        AttenteClient = "En attente client",
                        Resolu = "Résolu",
                        Ferme = "Fermé";

    public static readonly string[] Statuts = { Ouvert, EnCours, AttenteClient, Resolu, Ferme };
    public static readonly string[] Priorites = { "Basse", "Normale", "Haute", "Urgente" };
    public static readonly string[] Types =
    {
        "Produit défectueux",
        "Clé / code invalide",
        "Livraison",
        "Retour / Remboursement",
        "Erreur de commande",
        "Autre"
    };
    public static readonly string[] Roles = { "Client", "Agent", "Systeme" };
}

public record Ticket(
    long Id, long? CommandeId, string ClientNom, string ClientEmail,
    string Type, string Sujet, string Statut, string Priorite,
    string? Agent, DateTime CreeLe, DateTime MajLe);

public record Message(long Id, long TicketId, string Auteur, string Role, string Contenu, DateTime DateMessage);

// Copie locale des commandes du site (table `commandes` MySQL)
public record CommandeInfo(long Id, string Prenom, string Nom, string Email, decimal Total, string Status, string CreatedAt);

// Copie locale de `commande_items`
public record ItemCommande(long CommandeId, long? JeuId, string Titre, decimal Prix, int Quantite);
