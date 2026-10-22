# Makefile — raccourcis pour lancer/arrêter les conteneurs Docker
# par environnement (dev / test / prod).
#
# Chaque cible ci-dessous n'est qu'un raccourci vers les commandes déjà
# documentées dans DOCKER.md : docker compose sur le fichier de base
# (docker-compose.yml) + l'override de l'environnement + le bon .env.
#
# Prérequis : avoir copié .env.<env>.example vers .env.<env> et rempli
# les vraies valeurs (voir DOCKER.md).

# Partie commune à toutes les commandes : factorisée ici pour ne pas
# la répéter 6 fois et pour n'avoir qu'un seul endroit à modifier si
# elle doit changer un jour.
COMPOSE = docker compose -f docker-compose.yml

# Nom de projet Compose : préfixe automatiquement les noms de conteneurs,
# réseaux et volumes (ex. monapp-dev-web-1, monapp-prod-web-1...) pour que
# dev/test/prod ne se marchent jamais dessus, même lancés en parallèle.
# À remplacer par le nom réel du projet si besoin.
PROJECT = ptit_budget

.PHONY: help \
        up-dev down-dev logs-dev \
        up-test down-test mongo-test \
        up-prod down-prod logs-prod

help:
	@echo "Cibles disponibles :"
	@echo "  make up-dev     / make down-dev     / make logs-dev"
	@echo "  make up-test    / make down-test    / make mongo-test"
	@echo "  make up-prod    / make down-prod    / make logs-prod"

# --- Garde-fous : on vérifie que le .env attendu existe avant de lancer
# quoi que ce soit, plutôt que de laisser docker compose échouer avec
# un message obscur si le fichier manque. ---
.env.dev:
	@echo "❌ .env.dev manquant : copie .env.dev.example vers .env.dev et remplis-le (voir DOCKER.md)." && exit 1

.env.test:
	@echo "❌ .env.test manquant : copie .env.test.example vers .env.test et remplis-le (voir DOCKER.md)." && exit 1

.env.prod:
	@echo "❌ .env.prod manquant : copie .env.prod.example vers .env.prod et remplis-le (voir DOCKER.md)." && exit 1

## --- DEV : code monté en direct, données Mongo conservées entre 2 lancements ---
up-dev: .env.dev
	$(COMPOSE) -f docker-compose.dev.yml --env-file .env.dev -p $(PROJECT)-dev up --build

down-dev: .env.dev
	$(COMPOSE) -f docker-compose.dev.yml --env-file .env.dev -p $(PROJECT)-dev down

logs-dev: .env.dev
	$(COMPOSE) -f docker-compose.dev.yml --env-file .env.dev -p $(PROJECT)-dev logs -f

## --- TEST : base Mongo vierge (tmpfs) à chaque lancement ---
up-test: .env.test
	$(COMPOSE) -f docker-compose.test.yml --env-file .env.test -p $(PROJECT)-test up --build

down-test: .env.test
	$(COMPOSE) -f docker-compose.test.yml --env-file .env.test -p $(PROJECT)-test down

# Uniquement Mongo (sans l'API), en arrière-plan : pour lancer `dotnet test`
# depuis ta machine, les tests démarrant eux-mêmes l'API en mémoire.
mongo-test: .env.test
	$(COMPOSE) -f docker-compose.test.yml --env-file .env.test -p $(PROJECT)-test up -d mongo

## --- PROD : image de la CI, Mongo isolé avec volume persistant ---
up-prod: .env.prod
	$(COMPOSE) -f docker-compose.prod.yml --env-file .env.prod -p $(PROJECT)-prod pull api
	$(COMPOSE) -f docker-compose.prod.yml --env-file .env.prod -p $(PROJECT)-prod up -d

# Volontairement PAS de cible "down-prod-v" ou équivalent avec -v :
# DOCKER.md est formel, -v en prod supprimerait le volume mongo_prod.
# Le seul "down" disponible ici est donc le safe one.
down-prod: .env.prod
	$(COMPOSE) -f docker-compose.prod.yml --env-file .env.prod -p $(PROJECT)-prod down

logs-prod: .env.prod
	$(COMPOSE) -f docker-compose.prod.yml --env-file .env.prod -p $(PROJECT)-prod logs -f