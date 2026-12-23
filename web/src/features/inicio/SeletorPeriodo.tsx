import { CalendarDaysIcon, CalendarRangeIcon } from 'lucide-react'
import { useId } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { NavegadorMes } from '@/componentes/NavegadorMes'
import { usePeriodo } from '@/features/inicio/usePeriodo'

export function SeletorPeriodo() {
  const id = useId()
  const { mes, doMes, porDatas, periodo, aplicar } = usePeriodo()
  const { de, ate } = periodo
  const mudarData = (nome: 'de' | 'ate', valor: string) => valor && aplicar({ de, ate, [nome]: valor })

  return (
    <div className="flex flex-wrap items-end gap-2">
      {porDatas ? (
        <>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${id}-de`}>De</Label>
            <Input id={`${id}-de`} type="date" value={de} onChange={({ target }) => mudarData('de', target.value)} />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${id}-ate`}>Até</Label>
            <Input id={`${id}-ate`} type="date" value={ate} onChange={({ target }) => mudarData('ate', target.value)} />
          </div>
          <Button variant="outline" onClick={() => aplicar({ de: '', ate: '' })}>
            <CalendarDaysIcon />
            Ver por mês
          </Button>
        </>
      ) : (
        <>
          <NavegadorMes mes={mes} aoMudar={(novo) => aplicar({ mes: novo })} />
          <Button variant="outline" onClick={() => aplicar(doMes)}>
            <CalendarRangeIcon />
            Escolher datas
          </Button>
        </>
      )}
    </div>
  )
}
