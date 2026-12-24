const semUso = ['react-native-gesture-handler', 'react-native-reanimated', 'react-native-worklets']

module.exports = {
  dependencies: Object.fromEntries(semUso.map((nome) => [nome, { platforms: { android: null, ios: null } }])),
}
