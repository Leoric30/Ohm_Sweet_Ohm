# Ohm Sweet Ohm ⚡

**Videojuego educativo en 3D para aprender a hacer instalaciones y reparaciones eléctricas residenciales de forma segura.**

El jugador es un electricista que empieza su carrera en una pequeña ciudad. Recibe trabajos de los vecinos, maneja su camioneta hasta la casa, entra, toma las herramientas correctas y sigue el procedimiento seguro paso a paso. Cada error se convierte en una explicación, no en un accidente.

> Estado: **prototipo 0.2** · Unity 6.5 (6000.5.8f1) · Universal Render Pipeline

---

## Capturas

| | |
|---|---|
| ![Vista general de la ciudad](Documentos/Evidencias/01_vista_general.webp) | ![Vista superior del mapa](Documentos/Evidencias/02_vista_superior.webp) |
| Vista general de la ciudad | Vista superior del mapa |
| ![Camioneta, escalera y NPC en la calle](Documentos/Evidencias/03_calle_camioneta_npc.webp) | ![Vista lateral de la ciudad](Documentos/Evidencias/04_vista_lateral.webp) |
| Camioneta, escalera y NPC en la calle | Vista lateral de la ciudad |
| ![Vista frontal de la ciudad](Documentos/Evidencias/05_vista_frontal.webp) | |
| Vista frontal de la ciudad | |

## Objetivo

Enseñar a realizar modificaciones eléctricas residenciales básicas —cambiar un foco, un apagador, un contacto o tender cable nuevo— aprendiendo a usar las herramientas necesarias, mediante la práctica en un entorno 3D interactivo y sin riesgos.

## Qué se puede hacer en el prototipo

- Recorrer una ciudad en **primera persona** con el electricista.
- **Subir a la camioneta** y manejar por la ciudad para llegar más rápido.
- Ver **vecinos que caminan solos** por aceras y cruces, con animación.
- Seguir el **indicador flotante** que marca la casa con trabajo.
- **Entrar a una casa** con interior.
- Completar la primera misión: **cambiar el foco** — tomar foco y escalera, colocar la escalera bajo el socket, subir, enroscar el foco (con animación) y ver cómo enciende.

## Controles

| Acción | A pie | En la camioneta | En la escalera |
|---|---|---|---|
| Moverse | `W` `A` `S` `D` | `W` acelerar · `S` frenar/reversa · `A` `D` girar | — |
| Mirar | Mouse | Cámara fija detrás | Mouse |
| Correr | `Shift` | — | — |
| Agacharse | `C` | — | `C` bajar |
| Saltar / Freno / Bajar | `Espacio` saltar | `Espacio` freno de mano | `Espacio` bajar |
| Interactuar | `E` | `E` bajar de la camioneta | `E` enroscar el foco |
| Liberar el cursor | `Esc` | `Esc` | `Esc` |

## Requisitos

- **Unity 6.5 (6000.5.8f1)** con soporte para Windows.
- Paquetes (se instalan solos al abrir el proyecto): Universal RP, Input System, AI Navigation.
- Windows 10/11.

## Cómo abrir el proyecto

1. Clona el repositorio en una ruta corta, por ejemplo `C:\Unity\OhmSweetOhm` (evita OneDrive y rutas largas).
2. Copia la carpeta de modelos 3D en `Assets/Models` (ver la sección **Modelos 3D**).
3. En Unity Hub: **Add → Add project from disk** y elige la carpeta.
4. Abre la escena `Assets/Scenes/SampleScene.unity` y presiona **Play**.

## Modelos 3D

Todos los modelos (ciudad, casas, personajes, camioneta, socket, foco y escalera) se generaron con **Meshy AI**. Varios archivos FBX superan los 100 MB, el límite de GitHub, por lo que la carpeta `Assets/Models` **no se incluye en este repositorio** y se comparte por separado.

## Estructura del proyecto

```
Assets/
├─ Scenes/          SampleScene (ciudad, misión y NavMesh horneado)
├─ Scripts/
│  ├─ Player/       Movimiento en primera persona, cámara y entrada
│  ├─ Interaction/  Interacción con E, mira, puerta de la casa
│  ├─ Characters/   NPC autónomos, animación, cámara de seguimiento
│  ├─ Vehicles/     Camioneta: manejo, subir y bajar
│  ├─ Misiones/     Misión del foco
│  ├─ Map/          Indicadores de trabajo y mapa
│  ├─ Levels/ Lives/ Economy/ Exam/ Procedures/   Sistemas de niveles, vidas, monedas, examen y seguridad
│  └─ Editor/       Menú "Electricista → Ciudad" para configurar la escena
├─ Animations/      Animator de los NPC
└─ Settings/        URP
Documentos/         Documento de concepto y documento de desarrollo (PDF)
```

## Herramienta del editor

La escena se configura desde el menú **Electricista → Ciudad** de Unity (solo en `SampleScene` y con el juego detenido):

| Paso | Qué hace |
|---|---|
| 0. Reparar colisiones | Colisiones ligeras en edificios y reales en terreno y casa interior |
| 1. Configurar NPC | Electricista en primera persona; los demás NPC autónomos |
| 2. Preparar navegación | NavMesh, obstáculos y áreas de calle y cruce |
| 3. Volumen de calle / cruce | Zonas prohibidas y pasos peatonales para los NPC |
| 4. Poner modelos con rig | NPC con esqueleto y animaciones |
| 5. Organizar indicadores | Marcadores de trabajo sobre las casas |
| 6. Configurar camioneta | Manejo, cámara y obstáculo de navegación |
| 7. Crear misión: cambiar el foco | Misión alrededor del socket colgante |
| 8. Puerta | Entrada y salida de la casa |

## Documentación

- [`Documentos/Ohm_Sweet_Ohm_Documento_de_Concepto.pdf`](Documentos/Ohm_Sweet_Ohm_Documento_de_Concepto.pdf) — idea, objetivos y características del juego.
- [`Documentos/Ohm_Sweet_Ohm_Documento_de_Desarrollo.pdf`](Documentos/Ohm_Sweet_Ohm_Documento_de_Desarrollo.pdf) — escena, interacción, controles, misión, desarrollo y próximos pasos.

## Próximas mejoras

- Conectar la misión al sistema de niveles, vidas y monedas.
- Paso de seguridad en la misión del foco (apagar antes de trabajar).
- Interfaz con Canvas: briefing, pausa y misión completada.
- Trabajo 2: cambio de contacto con bloqueo y etiquetado y multímetro.
- Sonido, animación Idle de los NPC y guardado de progreso.

## Tecnologías

Unity 6.5 · C# · Universal Render Pipeline · Input System · AI Navigation (NavMesh) · Meshy AI

---

*Los procedimientos eléctricos del juego toman como referencia la NOM-029-STPS y la NOM-001-SEDE; todo el contenido técnico debe ser revisado por un docente o especialista antes de usarse con fines de enseñanza.*
