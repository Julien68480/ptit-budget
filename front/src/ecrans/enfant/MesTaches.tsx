import { Ionicons } from '@expo/vector-icons';
import { useCallback, useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import { mettreEnFileDeclaration } from '../../adapters/actionsLocales';
import { chargerMesTaches } from '../../adapters/taches';
import { Tache } from '../../domain/taches';
import { BandeauHorsLigne } from '../../ui/BandeauHorsLigne';
import { EnTete } from '../../ui/EnTete';
import { Liste } from '../../ui/Liste';
import { MessageErreur } from '../../ui/MessageErreur';
import { useChargement } from '../../ui/useChargement';
import { arrondi, couleurs } from '../../ui/theme';

type Props = { utilisateurId: string; surDeconnexion: () => void };

// Écran « Espace enfant » de la maquette : la liste des tâches de l'enfant connecté,
// avec un bouton « Fait ! » sur chaque tâche disponible (déclaration, US1).
// Hors ligne : la dernière copie enregistrée sur le téléphone, et les déclarations restent
// en file (« En attente d'envoi ») jusqu'au retour du serveur.
export function MesTaches({ utilisateurId, surDeconnexion }: Props) {
  // useCallback : la même fonction tant que l'enfant ne change pas (sinon useChargement
  // verrait une nouvelle fonction à chaque affichage et rechargerait en boucle).
  const charger = useCallback(() => chargerMesTaches(utilisateurId), [utilisateurId]);
  const { donnees, erreur, chargement, actualiser } = useChargement(charger);

  const [tacheEnEnvoi, setTacheEnEnvoi] = useState<string | null>(null);   // id de la tâche en cours d'envoi
  const [erreurAction, setErreurAction] = useState<string | null>(null);

  // Confirmation avant l'envoi : une déclaration compte tout de suite dans la limite,
  // un appui par erreur bloquerait la tâche jusqu'à ce que le parent la refuse.
  function confirmerDeclaration(tache: Tache) {
    Alert.alert(
      'Tâche terminée ?',
      `Tu confirmes avoir fait « ${tache.titre} » ? Ton parent devra la valider.`,
      [
        { text: 'Annuler', style: 'cancel' },
        { text: 'Oui, c\'est fait', onPress: () => declarer(tache) },
      ],
      { cancelable: true },   // Android : toucher en dehors de la fenêtre = Annuler
    );
  }

  // Un seul chemin, en ligne comme hors ligne : la déclaration entre dans la file (avec sa clé),
  // puis le rechargement vide la file avant de relire la liste. En ligne, elle part aussitôt ;
  // hors ligne, elle reste « En attente d'envoi ».
  async function declarer(tache: Tache) {
    setTacheEnEnvoi(tache.id);
    setErreurAction(null);
    try {
      await mettreEnFileDeclaration(utilisateurId, tache);
      await actualiser();
    } catch {
      setErreurAction('La déclaration n\'a pas pu être enregistrée sur le téléphone.');
    } finally {
      setTacheEnEnvoi(null);
    }
  }

  const enAttente = donnees?.enAttente ?? [];
  // Nombre de déclarations en file par tâche (pour l'affichage et la limite hors ligne).
  const enAttenteParTache = new Map<string, number>();
  for (const a of enAttente) enAttenteParTache.set(a.tacheId, (enAttenteParTache.get(a.tacheId) ?? 0) + 1);

  // En haut de la liste : erreurs et refus, puis l'état hors ligne, puis la file.
  const messages = [erreurAction, ...(donnees?.refus ?? [])].filter((m): m is string => m !== null);
  const bandeau = (
    <View>
      {messages.map((m) => <MessageErreur key={m} message={m} />)}
      {donnees?.horsLigne && <BandeauHorsLigne misAJourLe={donnees.misAJourLe} />}
      {enAttente.length > 0 && <BandeauEnAttente nombre={enAttente.length} />}
    </View>
  );

  return (
    <View style={styles.ecran}>
      <EnTete surtitre="Bonjour !" titre="Mes tâches" surDeconnexion={surDeconnexion} />
      <Liste
        donnees={donnees?.liste ?? null}
        erreur={erreur}
        chargement={chargement}
        actualiser={actualiser}
        messageVide="Aucune tâche pour le moment."
        bandeau={bandeau}
        rendu={(tache) => (
          <CarteTache
            tache={tache}
            nombreEnAttente={enAttenteParTache.get(tache.id) ?? 0}
            enEnvoi={tacheEnEnvoi === tache.id}
            // Un seul envoi à la fois : tous les boutons sont bloqués pendant un envoi.
            bloque={tacheEnEnvoi !== null}
            surFait={() => confirmerDeclaration(tache)}
          />
        )}
      />
    </View>
  );
}

function BandeauEnAttente({ nombre }: { nombre: number }) {
  return (
    <View style={styles.bandeauAttente}>
      <Ionicons name="time-outline" size={20} color={couleurs.primaire} />
      <Text style={styles.texteAttente}>
        {nombre === 1 ? '1 déclaration en attente d\'envoi' : `${nombre} déclarations en attente d'envoi`}.
        Elle{nombre > 1 ? 's' : ''} partir{nombre > 1 ? 'ont' : 'a'} dès que le serveur répondra.
      </Text>
    </View>
  );
}

type PropsCarte = { tache: Tache; nombreEnAttente: number; enEnvoi: boolean; bloque: boolean; surFait: () => void };

function CarteTache({ tache, nombreEnAttente, enEnvoi, bloque, surFait }: PropsCarte) {
  const disponible = tache.statut === 'Disponible';
  // Hors ligne, le compteur du serveur ne bouge pas : on compte aussi les déclarations en file,
  // pour ne pas en mettre en file une de trop (elle serait refusée à l'envoi).
  const restantes = tache.executionMax - tache.executionFaite - nombreEnAttente;
  const peutDeclarer = disponible && restantes > 0;

  return (
    <View style={[styles.carte, disponible ? styles.carteDisponible : styles.carteInactive]}>
      <View style={styles.textes}>
        <Text style={[styles.titre, !disponible && styles.texteInactif]}>{tache.titre}</Text>
        <Text style={styles.detail}>
          {tache.typeTache === 'Commune' ? 'Commune' : 'Pour moi'} · {tache.executionFaite}/{tache.executionMax}
        </Text>
        {nombreEnAttente > 0 && (
          <Text style={styles.enAttente}>
            ⏳ {nombreEnAttente === 1 ? 'En attente d\'envoi' : `${nombreEnAttente} en attente d'envoi`}
          </Text>
        )}
      </View>
      {peutDeclarer ? (
        <Pressable
          accessibilityRole="button"
          accessibilityLabel={`Déclarer « ${tache.titre} » comme faite`}
          disabled={bloque}
          onPress={surFait}
          style={({ pressed }) => [styles.bouton, (pressed || bloque) && styles.boutonAttenue]}
        >
          {enEnvoi ? (
            <ActivityIndicator size="small" color={couleurs.surface} />
          ) : (
            <>
              <Ionicons name="checkmark" size={16} color={couleurs.surface} />
              <Text style={styles.texteBouton}>Fait !</Text>
            </>
          )}
        </Pressable>
      ) : !disponible ? (
        <Text style={styles.pastille}>{tache.statut === 'Verrouillee' ? 'Limite atteinte' : 'Indisponible'}</Text>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  ecran: { flex: 1, backgroundColor: couleurs.fond },
  carte: { flexDirection: 'row', alignItems: 'center', borderRadius: arrondi + 4, padding: 16 },
  carteDisponible: { backgroundColor: '#E3F5EA' },   // vert pâle de la maquette
  carteInactive: { backgroundColor: '#ECECF1' },     // gris de la maquette
  textes: { flex: 1 },
  titre: { fontSize: 16, fontWeight: '700', color: couleurs.texte },
  texteInactif: { color: couleurs.texteDiscret },
  detail: { fontSize: 13, color: couleurs.texteDiscret, marginTop: 4 },
  enAttente: { fontSize: 13, fontWeight: '600', color: couleurs.primaire, marginTop: 4 },
  pastille: {
    fontSize: 12, fontWeight: '600', color: couleurs.texteDiscret, backgroundColor: couleurs.surface,
    paddingHorizontal: 10, paddingVertical: 6, borderRadius: 999, overflow: 'hidden',
  },
  bouton: {
    flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: 4,
    backgroundColor: couleurs.primaire, borderRadius: 999,
    paddingHorizontal: 14, paddingVertical: 8, minWidth: 84, minHeight: 36,
  },
  boutonAttenue: { opacity: 0.6 },
  texteBouton: { color: couleurs.surface, fontSize: 14, fontWeight: '700' },
  bandeauAttente: {
    flexDirection: 'row', alignItems: 'center', gap: 10,
    backgroundColor: couleurs.primaireClair, borderRadius: arrondi,
    borderLeftWidth: 4, borderLeftColor: couleurs.primaire,
    paddingVertical: 12, paddingHorizontal: 14, marginBottom: 20,
  },
  texteAttente: { flex: 1, color: couleurs.texte, fontSize: 14 },
});
