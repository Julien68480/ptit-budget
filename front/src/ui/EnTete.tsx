import { Ionicons } from '@expo/vector-icons';
import { Pressable, StatusBar, StyleSheet, Text, View } from 'react-native';
import { couleurs } from './theme';

type Props = { surtitre: string; titre: string; surDeconnexion: () => void };

// Bandeau violet arrondi du haut des écrans (maquette), avec un bouton de déconnexion.
export function EnTete({ surtitre, titre, surDeconnexion }: Props) {
  return (
    <View style={styles.bandeau}>
      <View style={styles.textes}>
        <Text style={styles.surtitre}>{surtitre}</Text>
        <Text style={styles.titre}>{titre}</Text>
      </View>
      <Pressable onPress={surDeconnexion} hitSlop={10} accessibilityLabel="Se déconnecter" style={styles.bouton}>
        <Ionicons name="log-out-outline" size={22} color="#fff" />
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  bandeau: {
    flexDirection: 'row', alignItems: 'flex-end', backgroundColor: couleurs.primaire,
    // Android : la barre d'état (heure, batterie) est par-dessus l'app, on la laisse libre.
    paddingTop: (StatusBar.currentHeight ?? 24) + 24, paddingBottom: 24, paddingHorizontal: 20,
    borderBottomLeftRadius: 24, borderBottomRightRadius: 24,
  },
  textes: { flex: 1 },
  surtitre: { color: '#fff', opacity: 0.85, fontSize: 12, fontWeight: '600', letterSpacing: 0.5, marginBottom: 4 },
  titre: { color: '#fff', fontSize: 22, fontWeight: 'bold' },
  bouton: { padding: 8, borderRadius: 999, backgroundColor: 'rgba(255,255,255,0.18)' },
});
