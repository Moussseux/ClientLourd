# HeinzGamer SAV — application Windows WPF

Cette version est un **client lourd Windows WPF** : elle s'ouvre dans une fenêtre Windows et n'utilise pas de navigateur.

## Ouvrir dans Visual Studio 2022
1. Décompresser l'archive.
2. Ouvrir `HeinzGamerSav.sln` dans Visual Studio 2022.
3. Vérifier que la charge de travail **Développement Desktop .NET** est installée et que le SDK .NET 8 est présent.
4. Laisser Visual Studio restaurer le package NuGet `Microsoft.Data.Sqlite`.
5. Sélectionner `HeinzGamerSav` comme projet de démarrage puis appuyer sur **F5**.

## Compte administrateur initial
- E-mail : `admin@heinzgamer.fr`
- Mot de passe : `ChangeMoi-2026!`

Changez ce mot de passe après la première connexion. La base SQLite est créée dans `%LOCALAPPDATA%\HeinzGamerSav\sav.db`.

## Fonctions incluses
- Inscription et connexion des clients (mots de passe hachés PBKDF2).
- Espace client et historique de ses tickets.
- Création de tickets avec catégorie, sujet et description.
- Conversation client / support.
- Espace administrateur : vue de tous les tickets, détail, réponses et changement de statut.
- Données conservées localement dans SQLite.

## Important
Cette version est une application locale monoposte. Pour que plusieurs clients et agents se connectent depuis des ordinateurs différents, il faudra ensuite héberger une API et une base de données centralisées, avec authentification et autorisations côté serveur. Le projet a été préparé pour .NET 8 WPF ; la compilation doit être vérifiée sur un poste Windows avec Visual Studio et le SDK .NET 8.
