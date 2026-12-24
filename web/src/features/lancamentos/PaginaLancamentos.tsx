import { CalendarIcon, ListIcon, UploadIcon } from 'lucide-react'
import { useDeferredValue } from 'react'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { Seletor } from '@/componentes/Seletor'
import { useFiltros } from '@/componentes/useFiltros'
import { opcoesCategoria, opcoesDe } from '@/features/cadastros/opcoes'
import { useCadastro } from '@/features/cadastros/recursos'
import { usePodeEditar, usePodeVer } from '@/features/conta/useAcesso'
import { Calendario } from '@/features/lancamentos/Calendario'
import { ExportarLancamentos } from '@/features/lancamentos/ExportarLancamentos'
import { FiltrosSalvos } from '@/features/lancamentos/FiltrosSalvos'
import { ListaLancamentos } from '@/features/lancamentos/ListaLancamentos'
import { opcoesStatus, opcoesTipo } from '@/features/lancamentos/rotulos'
import type { Filtros } from '@/features/lancamentos/useLancamentos'
import { limitesDoMes } from '@/lib/formatos'

const nomesFiltros = ['busca', 'conta', 'categoria', 'tipo', 'situacao']

export function PaginaLancamentos() {
  const { mes, ler, mudar, aplicar } = useFiltros()
  const podeEditar = usePodeEditar('lancamentos')
  const podeVerCalendario = usePodeVer('relatorios')
  const emCalendario = podeVerCalendario && ler('visao') === 'calendario'
  const { data: contas } = useCadastro('contas')
  const { data: categorias } = useCadastro('categorias')
  const busca = useDeferredValue(ler('busca'))
  const { de, ate } = limitesDoMes(mes)
  const filtros: Filtros = {
    De: de,
    Ate: ate,
    ContaId: ler('conta') || undefined,
    CategoriaId: ler('categoria') || undefined,
    Tipo: ler('tipo') || undefined,
    Status: ler('situacao') || undefined,
    Busca: busca || undefined,
  }
  const consulta = new URLSearchParams(nomesFiltros.filter(ler).map((nome) => [nome, ler(nome)])).toString()
  const aplicarConsulta = (salva: string) => {
    const valores = new URLSearchParams(salva)
    aplicar(Object.fromEntries(nomesFiltros.map((nome) => [nome, valores.get(nome) ?? ''])))
  }
  const opcoesDeCategoria = [...opcoesCategoria(categorias, 'despesa'), ...opcoesCategoria(categorias, 'receita')]

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Lançamentos</h1>
        <div className="flex flex-wrap items-center gap-2">
          <NavegadorMes mes={mes} aoMudar={(novo) => mudar('mes', novo)} />
          {podeVerCalendario && (
            <Button variant="outline" className="print:hidden" onClick={() => mudar('visao', emCalendario ? '' : 'calendario')}>
              {emCalendario ? <ListIcon /> : <CalendarIcon />}
              {emCalendario ? 'Lista' : 'Calendário'}
            </Button>
          )}
          <FiltrosSalvos consulta={consulta} podeEditar={podeEditar} aoAplicar={aplicarConsulta} />
          {podeEditar && (
            <Button asChild variant="outline" className="print:hidden">
              <Link to="/importar">
                <UploadIcon />
                Importar
              </Link>
            </Button>
          )}
          <ExportarLancamentos mes={mes} filtros={filtros} />
        </div>
      </div>
      <div className="grid grid-cols-2 gap-2 lg:grid-cols-5">
        <Input
          type="search"
          aria-label="Buscar na descrição"
          placeholder="Buscar"
          maxLength={100}
          className="col-span-2 lg:col-span-1"
          value={ler('busca')}
          onChange={(evento) => mudar('busca', evento.target.value)}
        />
        <Seletor rotulo="Filtrar conta" valor={ler('conta')} aoMudar={(v) => mudar('conta', v)} opcoes={opcoesDe(contas, [ler('conta')])} vazio="Todas as contas" />
        <Seletor rotulo="Filtrar categoria" valor={ler('categoria')} aoMudar={(v) => mudar('categoria', v)} opcoes={opcoesDeCategoria} vazio="Todas as categorias" />
        <Seletor rotulo="Filtrar tipo" valor={ler('tipo')} aoMudar={(v) => mudar('tipo', v)} opcoes={opcoesTipo} vazio="Todos os tipos" />
        <Seletor rotulo="Filtrar situação" valor={ler('situacao')} aoMudar={(v) => mudar('situacao', v)} opcoes={opcoesStatus} vazio="Todas as situações" />
      </div>
      {emCalendario ? (
        <Calendario de={de} ate={ate} dia={ler('dia')} filtros={filtros} aoEscolher={(dia) => mudar('dia', dia)} />
      ) : (
        <ListaLancamentos
          key={JSON.stringify(filtros)}
          filtros={filtros}
          vazio="Use o botão Novo lançamento ou a tecla N para registrar."
        />
      )}
    </>
  )
}
