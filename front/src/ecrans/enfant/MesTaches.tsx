import { useCallback } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { chargerMesTaches } from '../../adapters/taches';
import { Tache } from '../../domain/taches';
import { BandeauHorsLigne } from '../../ui/BandeauHorsLigne';
import { EnTete } from '../../ui/EnTete';
import { Liste } from '../../ui/Liste';
import { useChargement } from '../../ui/useChargement';
import { arrondi, couleurs } from '../../ui/theme';

type Props = { utilisateurId: string; surDeconnexion: () => void };

// Écran « Espace enfant » de la maquette : la liste des tâches de l'enfant connecté.
// Hors ligne, la dernière copie enregistrée sur le téléphone, avec un bandeau.
export function MesTaches({ utilisateurId, surDeconnexion }: Props) {
  // useCallback : la même fonction tant que l'enfant ne change pas (sinon useChargement
  // verrait une nouvelle fonction à chaque affichage et rechargerait en boucle).
  const charger = useCallback(() => chargerMesTaches(utilisateurId), [utilisateurId]);
  const { donnees, erreur, chargement, actualiser } = useChargement(charger);

  return (
    <View style={styles.ecran}>
      <EnTete surtitre="Bonjour !" titre="Mes tâches" surDeconnexion={surDeconnexion} />
      <Liste
        donnees={donnees?.taches ?? null}
        erreur={erreur}
        chargement={chargement}
        actualiser={actualiser}
        messageVide="Aucune tâche pour le moment."
        bandeau={donnees?.horsLigne ? <BandeauHorsLigne misAJourLe={donnees.misAJourLe} /> : undefined}
        rendu={(tache) => <CarteTache tache={tache} />}
      />
    </View>
  );
}

function CarteTache({ tache }: { tache: Tache }) {
  const disponible = tache.statut === 'Disponible';
  return (
    <View style={[styles.carte, disponible ? styles.carteDisponible : styles.carteInactive]}>
      <View style={styles.textes}>
        <Text style={[styles.titre, !disponible && styles.texteInactif]}>{tache.titre}</Text>
        <Text style={styles.detail}>
          {tache.typeTache === 'Commune' ? 'Commune' : 'Pour moi'} · {tache.executionFaite}/{tache.executionMax}
        </Text>
      </View>
      {!disponible && (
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
});
