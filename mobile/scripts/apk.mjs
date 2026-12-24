import { execFileSync } from 'node:child_process'
import { mkdirSync, readdirSync, writeFileSync } from 'node:fs'
import { join, resolve } from 'node:path'

const { ANDROID_HOME, MOICASH_CHAVE, MOICASH_CHAVE_SENHA, MOICASH_ARQUITETURAS = 'arm64-v8a,armeabi-v7a' } = process.env
if (!ANDROID_HOME || !MOICASH_CHAVE || !MOICASH_CHAVE_SENHA) {
  throw new Error('Defina ANDROID_HOME, MOICASH_CHAVE (arquivo da chave) e MOICASH_CHAVE_SENHA (arquivo com a senha)')
}

const rodar = (programa, argumentos, pasta = '.') =>
  execFileSync(programa, argumentos, { cwd: pasta, stdio: 'inherit', shell: programa.endsWith('.bat') || programa === 'npx' })

const windows = process.platform === 'win32'
const maisNovo = (pasta) =>
  join(ANDROID_HOME, pasta, readdirSync(join(ANDROID_HOME, pasta)).toSorted((a, b) => a.localeCompare(b, 'en', { numeric: true })).at(-1))
const saida = resolve('dist', 'moicash.apk')

mkdirSync(resolve(saida, '..'), { recursive: true })

rodar('npx', ['expo', 'prebuild', '--platform', 'android', '--no-install', '--clean'])
writeFileSync(join('android', 'local.properties'), `cmake.dir=${maisNovo('cmake').replaceAll('\\', '/').replace(':', '\\:')}\n`)
rodar(
  windows ? resolve('android', 'gradlew.bat') : './gradlew',
  ['assembleRelease', '--no-daemon', '--console=plain', `-PreactNativeArchitectures=${MOICASH_ARQUITETURAS}`],
  'android',
)
rodar('java', [
  '-jar',
  join(maisNovo('build-tools'), 'lib', 'apksigner.jar'),
  'sign',
  '--ks',
  MOICASH_CHAVE,
  '--ks-pass',
  `file:${MOICASH_CHAVE_SENHA}`,
  '--out',
  saida,
  join('android', 'app', 'build', 'outputs', 'apk', 'release', 'app-release.apk'),
])
console.log(saida)
