# ptit-budget

Application de gamification familiale : les enfants déclarent des tâches réalisées, les parents les valident et créditent des points, échangeables contre des récompenses dont le prix varie dynamiquement selon l'offre et la demande.

Projet réalisé dans le cadre du fil rouge 4.0.3 (UHA 4.0), par Julien Simon.

## Stack technique

- **Backend** : API REST en C# / .NET 8 (ASP.NET Core, architecture en couches Domain / Application / Infrastructure / Api)
- **Base de données** : MongoDB
- **Application mobile** : React Native (à venir)
- **Conteneurisation** : Docker / Docker Compose

## État actuel

Le backend est en place avec un squelette d'architecture propre (Clean Architecture) et une connexion MongoDB fonctionnelle, mais la logique métier (tâches, récompenses, bourse dynamique) n'est pas encore implémentée : seul un endpoint de démonstration est exposé pour l'instant. L'application mobile n'a pas encore été démarrée.

## Structure du dépôt

```
ptit-budget/
├── Api/              # Point d'entrée ASP.NET Core (endpoints, Swagger, health checks)
├── Application/      # Cas d'usage / orchestration
├── Domain/           # Entités métier et logique pure
├── Infrastructure/   # Implémentations techniques (connexion MongoDB)
├── docker-compose*.yml, Dockerfile*  # Conteneurisation par environnement (dev / test / prod)
├── Makefile          # Raccourcis pour lancer/arrêter les conteneurs
└── DOCKER.md          # Détail du fonctionnement Docker par environnement
```

## Prérequis

- [Docker](https://www.docker.com/) et Docker Compose
- (Pour un lancement hors Docker) [.NET SDK 8.0](https://dotnet.microsoft.com/download)

## Installation

1. Cloner le dépôt :
   ```bash
   git clone ssh://git@git.uha4point0.fr:22222/UHA40/fil-rouge-2026/4.0.3/ptit-budget.git
   cd ptit-budget
   ```
2. Copier chaque fichier d'exemple d'environnement vers sa version réelle et renseigner de vraies valeurs (ces fichiers `.env.<env>` ne sont jamais commités) :
   ```bash
   cp .env.dev.example .env.dev
   cp .env.test.example .env.test
   cp .env.prod.example .env.prod
   ```

   Variables attendues dans chaque `.env.<env>` :

   | Variable | Rôle |
   | --- | --- |
   | `MONGO_USERNAME` | Utilisateur MongoDB |
   | `MONGO_PASSWORD` | Mot de passe MongoDB |
   | `MONGO_DB_NAME` | Nom de la base MongoDB |
   | `MONGO_PORT` | Port exposé par MongoDB (dev uniquement) |
   | `API_PORT` | Port exposé par l'API (dev et prod) |

## Lancer le projet

Avec Docker (recommandé — détail complet dans [`DOCKER.md`](./DOCKER.md)) :

```bash
# Développement (code monté en direct, rechargement automatique)
make up-dev

# Tests (base MongoDB vierge à chaque lancement)
make up-test

# Production (build figé, données MongoDB persistantes)
make up-prod
```

Arrêt :
```bash
make down-dev   # ou down-test / down-prod
```

Une fois lancé, l'API est disponible sur le port défini par `API_PORT` dans le `.env` correspondant, avec :
- Swagger (environnement dev uniquement) : `/swagger`
- Health check : `/health`
- Requêtes d'exemple prêtes à l'emploi : [`Api/back.http`](./Api/back.http)

Sans Docker :
```bash
dotnet restore
dotnet build
dotnet run --project Api
```
(nécessite de définir vous-même la variable d'environnement `MONGODB_URI`)

## Tests

Aucun projet de tests n'est encore présent dans le dépôt.

## CI/CD

Aucun pipeline GitLab CI n'est encore en place (pas de `.gitlab-ci.yml`).

## Conventions

- Réponses, commentaires de code et messages de commit en français, sauf éléments techniques universellement anglais.
- Style de code C# défini dans [`.editorconfig`](./.editorconfig) (indentation 4 espaces, interfaces préfixées `I`, encodage utf-8-bom, fins de ligne LF).
- Une branche par tâche, nommée `FR403-X-Description` (X = numéro de ticket Jira).
- Branches de base : `develop` et `main` ; merge vers `main` une fois la tâche validée ; seule `main` est présentée en soutenance.

## Documentation complémentaire

- [`DOCKER.md`](./DOCKER.md) — détail du fonctionnement Docker par environnement
- [`CLAUDE.md`](./CLAUDE.md) — contexte projet complet (règles métier, contraintes, état d'avancement)
- Documentation officielle du projet (cahier des charges, UML...) : Confluence
