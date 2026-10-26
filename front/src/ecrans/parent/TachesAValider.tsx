import { useCallback } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { chargerRealisationsEnAttente } from '../../adapters/taches';
import { RealisationEnAttente } from '../../domain/taches';
import { BandeauHorsLigne } from '../../ui/BandeauHorsLigne';
import { EnTete } from '../../ui/EnTete';
import { Liste } from '../../ui/Liste';
import { useChargement } from '../../ui/useChargement';
import { arrondi, couleurs } from '../../ui/theme';

type Props = { utilisateurId: string; surDeconnexion: () => void };

// Écran « Espace parent » de la maquette : les tâches déclarées par les enfants, à valider.
// Hors ligne, la dernière copie enregistrée sur le téléphone, avec un bandeau
// (consultation seulement : valider ou refuser exigera le réseau, décision du 26/10/2026).
export function TachesAValider({ utilisateurId, surDeconnexion }: Props) {
  const charger = useCallback(() => chargerRealisationsEnAttente(utilisateurId), [utilisateurId]);
  const { donnees, erreur, chargement, actualiser } = useChargement(charger);

  return (
    <View style={styles.ecran}>
      <EnTete surtitre="ESPACE PARENT" titre="Tâches à valider" surDeconnexion={surDeconnexion} />
      <Liste
        donnees={donnees?.liste ?? null}
        erreur={erreur}
        chargement={chargement}
        actualiser={actualiser}
        messageVide="Aucune tâche à valider."
        bandeau={donnees?.horsLigne ? <BandeauHorsLigne misAJourLe={donnees.misAJourLe} /> : undefined}
        rendu={(realisation) => <CarteRealisation realisation={realisation} />}
      />
    </View>
  );
}

function CarteRealisation({ realisation }: { realisation: RealisationEnAttente }) {
  const date = new Date(realisation.dateDeclaration).toLocaleString('fr-FR', {
    day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit',
  });
  return (
    <View style={styles.carte}>
      <Text style={styles.enfant}>{realisation.enfant.prenom.toUpperCase()}</Text>
      <Text style={styles.titre}>{realisation.titre}</Text>
      <Text style={styles.date}>Déclarée le {date}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  ecran: { flex: 1, backgroundColor: couleurs.fond },
  carte: {
    backgroundColor: couleurs.surface, borderRadius: arrondi + 4, padding: 16,
    // ombre légère de la maquette (elevation = Android)
    elevation: 2, shadowColor: '#000', shadowOpacity: 0.06, shadowRadius: 8, shadowOffset: { width: 0, height: 2 },
  },
  enfant: { fontSize: 11, fontWeight: '700', color: couleurs.primaire, letterSpacing: 0.5, marginBottom: 4 },
  titre: { fontSize: 16, fontWeight: '700', color: couleurs.texte },
  date: { fontSize: 13, color: couleurs.texteDiscret, marginTop: 4 },
});
