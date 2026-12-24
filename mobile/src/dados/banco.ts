import type { SQLiteBindValue, SQLiteDatabase } from 'expo-sqlite'

export type Valor = SQLiteBindValue

export type Banco = Pick<SQLiteDatabase, 'execAsync' | 'withTransactionAsync'> & {
  runAsync(sql: string, valores: Valor[]): Promise<unknown>
  getAllAsync<T>(sql: string, valores: Valor[]): Promise<T[]>
  getFirstAsync<T>(sql: string, valores: Valor[]): Promise<T | null>
}

const esquema = `
CREATE TABLE IF NOT EXISTS registro (
  entidade TEXT NOT NULL,
  id TEXT NOT NULL,
  rev INTEGER NOT NULL DEFAULT 0,
  data TEXT,
  dados TEXT,
  servidor TEXT,
  PRIMARY KEY (entidade, id)
);
CREATE INDEX IF NOT EXISTS ix_registro_data ON registro (entidade, data);
CREATE TABLE IF NOT EXISTS outbox (
  seq INTEGER PRIMARY KEY AUTOINCREMENT,
  op_id TEXT NOT NULL UNIQUE,
  entidade TEXT NOT NULL,
  id TEXT NOT NULL,
  acao TEXT NOT NULL,
  rev_base INTEGER,
  dados TEXT,
  estado TEXT NOT NULL DEFAULT 'pendente',
  enviada INTEGER NOT NULL DEFAULT 0,
  codigo TEXT,
  mensagem TEXT
);
CREATE INDEX IF NOT EXISTS ix_outbox_registro ON outbox (entidade, id, seq);
CREATE TABLE IF NOT EXISTS anexo (
  id TEXT PRIMARY KEY,
  lancamento_id TEXT NOT NULL,
  nome TEXT NOT NULL,
  tipo TEXT NOT NULL,
  conteudo BLOB NOT NULL,
  estado TEXT NOT NULL DEFAULT 'pendente',
  mensagem TEXT
);
CREATE INDEX IF NOT EXISTS ix_anexo_lancamento ON anexo (lancamento_id);
CREATE TABLE IF NOT EXISTS pergunta (
  lancamento_id TEXT PRIMARY KEY,
  sugestoes TEXT,
  resposta TEXT,
  mensagem TEXT
);
CREATE TABLE IF NOT EXISTS cursor (
  unico INTEGER PRIMARY KEY CHECK (unico = 1),
  rev INTEGER NOT NULL,
  permissao INTEGER,
  sincronizado_em TEXT
);
INSERT OR IGNORE INTO cursor (unico, rev) VALUES (1, 0);
PRAGMA user_version = 2;
`

const filas = new WeakMap<Banco, Promise<unknown>>()

export async function preparar(banco: Banco) {
  await banco.execAsync(esquema)
}

export async function transacao<T>(banco: Banco, tarefa: () => Promise<T>): Promise<T> {
  const anterior = filas.get(banco) ?? Promise.resolve()
  const atual = anterior.then(async () => {
    let resultado: T
    await banco.withTransactionAsync(async () => {
      resultado = await tarefa()
    })
    return resultado!
  })
  filas.set(
    banco,
    atual.catch(() => undefined),
  )
  return atual
}
