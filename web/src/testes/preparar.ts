import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

vi.stubGlobal('matchMedia', (consulta: string) => ({
  matches: false,
  media: consulta,
  addEventListener: vi.fn(),
  removeEventListener: vi.fn(),
}))

vi.stubGlobal(
  'ResizeObserver',
  class {
    observe = vi.fn()
    unobserve = vi.fn()
    disconnect = vi.fn()
  },
)

Object.assign(Element.prototype, {
  hasPointerCapture: () => false,
  releasePointerCapture: vi.fn(),
  scrollIntoView: vi.fn(),
})

configure({ asyncUtilTimeout: 4000 })

afterEach(cleanup)
