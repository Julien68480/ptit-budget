import { Ionicons } from '@expo/vector-icons';
import { useEffect, useRef } from 'react';
import { Animated, StyleSheet, Text } from 'react-native';
import { arrondi, couleurs } from './theme';

type Props = { message: string };

// Bandeau d'erreur réutilisable : fond rouge pâle, icône, texte foncé.
// Il apparaît en fondu en glissant légèrement vers le bas, à chaque nouveau message.
export function MessageErreur({ message }: Props) {
  const apparition = useRef(new Animated.Value(0)).current;   // 0 = caché, 1 = visible

  useEffect(() => {
    apparition.setValue(0);
    Animated.timing(apparition, { toValue: 1, duration: 220, useNativeDriver: true }).start();
  }, [message, apparition]);

  return (
    <Animated.View
      accessibilityRole="alert"   // annoncé par le lecteur d'écran
      style={[
        styles.bandeau,
        {
          opacity: apparition,
          transform: [{ translateY: apparition.interpolate({ inputRange: [0, 1], outputRange: [-6, 0] }) }],
        },
      ]}
    >
      <Ionicons name="alert-circle" size={20} color={couleurs.erreur} />
      <Text style={styles.texte}>{message}</Text>
    </Animated.View>
  );
}

const styles = StyleSheet.create({
  bandeau: {
    flexDirection: 'row', alignItems: 'center', gap: 10,
    backgroundColor: couleurs.erreurFond, borderRadius: arrondi,
    borderLeftWidth: 4, borderLeftColor: couleurs.erreur,
    paddingVertical: 12, paddingHorizontal: 14, marginBottom: 20,
  },
  texte: { flex: 1, color: couleurs.erreurTexte, fontSize: 14, fontWeight: '500' },
});
