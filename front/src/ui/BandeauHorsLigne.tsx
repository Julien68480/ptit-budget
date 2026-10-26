import { Ionicons } from '@expo/vector-icons';
import { StyleSheet, Text, View } from 'react-native';
import { arrondi, couleurs } from './theme';

type Props = { misAJourLe: string };   // date ISO de la dernière copie locale

// Bandeau affiché quand l'écran montre la copie locale (serveur injoignable) :
// l'utilisateur sait que les données peuvent avoir changé depuis.
export function BandeauHorsLigne({ misAJourLe }: Props) {
  const date = new Date(misAJourLe);
  const jour = date.toLocaleDateString('fr-FR', { day: '2-digit', month: '2-digit' });
  const heure = date.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' });

  return (
    <View accessibilityRole="alert" style={styles.bandeau}>
      <Ionicons name="cloud-offline-outline" size={20} color={couleurs.texteDiscret} />
      <Text style={styles.texte}>
        Hors ligne · mis à jour le {jour} à {heure}. Tirez vers le bas pour réessayer.
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  bandeau: {
    flexDirection: 'row', alignItems: 'center', gap: 10,
    backgroundColor: couleurs.surface, borderRadius: arrondi,
    borderLeftWidth: 4, borderLeftColor: couleurs.texteDiscret,
    paddingVertical: 12, paddingHorizontal: 14, marginBottom: 20,
  },
  texte: { flex: 1, color: couleurs.texte, fontSize: 14 },
});
