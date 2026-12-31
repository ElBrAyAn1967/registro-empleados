import { type HTMLInputTypeAttribute, useId } from 'react';

interface Props {
  readonly etiqueta: string;
  readonly nombre: string;
  readonly tipo?: HTMLInputTypeAttribute;
  readonly ayuda?: string;
  readonly valor: string;
  readonly alCambiar: (valor: string) => void;
  readonly error: string | undefined;
  /** Lo que otra persona dejó guardado, cuando es distinto de lo que se escribió aquí. */
  readonly ahora: string | undefined;
}

/** Un dato del empleado: su etiqueta, dónde escribirlo y, junto a él, qué hay que corregir. */
export function CampoEmpleado({ etiqueta, nombre, tipo = 'text', ayuda, valor, alCambiar, error, ahora }: Props) {
  const id = useId();

  return (
    <div className="campo">
      <label htmlFor={id}>{etiqueta}</label>
      <input
        id={id}
        name={nombre}
        type={tipo}
        value={valor}
        onChange={(evento) => alCambiar(evento.target.value)}
        required
        autoComplete="off"
        aria-invalid={error !== undefined}
        aria-describedby={`${id}-nota`}
      />
      <div id={`${id}-nota`} className="nota">
        {error !== undefined ? <p className="error">{error}</p> : ayuda && <p>{ayuda}</p>}
        {ahora !== undefined && (
          <p>
            Ahora está guardado: <strong>{ahora}</strong>
          </p>
        )}
      </div>
    </div>
  );
}
