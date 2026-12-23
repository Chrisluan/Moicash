const { getDefaultConfig } = require('expo/metro-config')

const configuracao = getDefaultConfig(__dirname)
configuracao.resolver.assetExts.push('wasm')

module.exports = configuracao
