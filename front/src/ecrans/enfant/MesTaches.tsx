import { Ionicons } from '@expo/vector-icons';
import { useCallback, useState } from 'react';
import { ActivityIndicator, Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import { ErreurApi } from '../../adapters/api';
import { chargerMesTaches, declarerTache } from '../../adapters/taches';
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
// Hors ligne, la dernière copie enregistrée sur le téléphone, avec un bandeau.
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

  async function declarer(tache: Tache) {
    setTacheEnEnvoi(tache.id);
    setErreurAction(null);
    try {
      await declarerTache(tache.id);
      // Succès : on relit la liste, c'est l'API qui fait foi (compteur, passage en Verrouillee).
      await actualiser();
    } catch (e) {
      // 409 / 422 / 404 : le message de l'API (ex. « Limite déjà atteinte »).
      setErreurAction(e instanceof ErreurApi ? e.message : 'Erreur inattendue.');
    } finally {
      setTacheEnEnvoi(null);
    }
  }

  // En haut de la liste : l'erreur de la dernière déclaration, sinon le bandeau hors ligne.
  const bandeau = erreurAction
    ? <MessageErreur message={erreurAction} />
    : donnees?.horsLigne ? <BandeauHorsLigne misAJourLe={donnees.misAJourLe} /> : undefined;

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

type PropsCarte = { tache: Tache; enEnvoi: boolean; bloque: boolean; surFait: () => void };

function CarteTache({ tache, enEnvoi, bloque, surFait }: PropsCarte) {
  const disponible = tache.statut === 'Disponible';
  return (
    <View style={[styles.carte, disponible ? styles.carteDisponible : styles.carteInactive]}>
      <View style={styles.textes}>
        <Text style={[styles.titre, !disponible && styles.texteInactif]}>{tache.titre}</Text>
        <Text style={styles.detail}>
          {tache.typeTache === 'Commune' ? 'Commune' : 'Pour moi'} · {tache.executionFaite}/{tache.executionMax}
        </Text>
      </View>
      {disponible ? (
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
      ) : (
        <Text style={styles.pastille}>{tache.statut === 'Verrouillee' ? 'Limite atteinte' : 'Indisponible'}</Text>
      )}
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
});
