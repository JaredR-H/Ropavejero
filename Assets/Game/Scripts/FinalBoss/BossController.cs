using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

public class BossController : Enemy, IRoomObjective
{
    /// El jefe de la sala actual (null si no hay).
    public static BossController Active { get; private set; }

    enum Attack { None, Melee, Ranged, Summon, Sack }
    enum Mode { Idle, Walk, Busy, Lunge, Stunned }

    [Header("Jefe")]
    [SerializeField] string bossName = "El Ropavejero";
    [Tooltip("Segundos quieto al empezar la pelea antes del primer movimiento.")]
    [SerializeField] float introDelay = 1.2f;
    [Tooltip("Marcado: tocar al jefe mata. Desmarcado: solo matan sus ataques (mas justo).")]
    [SerializeField] bool contactKills = false;
    [Tooltip("Empuje al recibir un golpe (sutil: no interrumpe sus ataques).")]
    [SerializeField] float hitKnockback = 1.5f;
    [Tooltip("Al caminar se detiene a esta distancia del jugador.")]
    [SerializeField] float stopDistance = 1.6f;

    [Header("Ritmo")]
    [Tooltip("Segundos caminando hacia el jugador entre un ataque y otro (al azar entre los dos).")]
    [SerializeField] Vector2 walkTime = new Vector2(0.8f, 1.6f);
    [Tooltip("Pausa despues de cada ataque.")]
    [SerializeField] float recoverTime = 0.5f;
    [Tooltip("Con esta fraccion de vida o menos se enoja: ataca mas rapido y repite mas.")]
    [SerializeField, Range(0f, 1f)] float enrageAt = 0.5f;
    [Tooltip("Multiplica los tiempos de carga y espera cuando esta enojado (0,75 = 25% mas rapido).")]
    [SerializeField, Range(0.3f, 1f)] float enragedPace = 0.75f;
    [SerializeField] int enragedExtraRepeats = 1;

    [Header("Eleccion de ataque segun la distancia")]
    [Tooltip("Menos que esto = CERCA.")]
    [SerializeField] float nearDistance = 3f;
    [Tooltip("Mas que esto = LEJOS. Entre las dos = MEDIA.")]
    [SerializeField] float farDistance = 6.5f;
    [Tooltip("Peso de cada ataque: X = cerca, Y = media, Z = lejos. Mayor = mas probable. 0 = nunca.")]
    [SerializeField] Vector3 meleeWeights = new Vector3(6f, 1f, 0f);
    [SerializeField] Vector3 rangedWeights = new Vector3(1f, 3f, 4f);
    [SerializeField] Vector3 sackWeights = new Vector3(1f, 3f, 2f);
    [SerializeField] Vector3 summonWeights = new Vector3(0.5f, 1.5f, 1.5f);
    [Tooltip("Multiplica el peso del ataque que acaba de hacer (para no repetir tanto).")]
    [SerializeField, Range(0f, 1f)] float repeatPenalty = 0.35f;

    [Header("Golpe al suelo")]
    [Tooltip("Golpes seguidos (al azar entre los dos).")]
    [SerializeField] Vector2Int meleeHits = new Vector2Int(1, 3);
    [Tooltip("Carga del primer golpe y de los siguientes del combo (mas corta, para sorprender).")]
    [SerializeField] float meleeCharge = 0.8f;
    [SerializeField] float meleeComboCharge = 0.5f;
    [Tooltip("A que distancia del jefe cae el puno (hacia el lado al que mira).")]
    [SerializeField] float slamReach = 1.7f;
    [Tooltip("Radio del golpe (circulo rojo de aviso).")]
    [SerializeField] float slamRadius = 1.4f;
    [Tooltip("Ajuste de la altura del impacto respecto a los pies.")]
    [SerializeField] float slamYOffset = 0f;
    [Tooltip("Segundos con el puno en el suelo despues del impacto.")]
    [SerializeField] float slamHold = 0.4f;
    [SerializeField] float meleeBetween = 0.25f;
    [SerializeField, Range(0f, 1f)] float meleeShake = 0.5f;
    [Tooltip("Piedras que salen volando del impacto.")]
    [SerializeField] int slamRocks = 9;
    [Tooltip("Onda expansiva del golpe (radio final).")]
    [SerializeField] float slamShockwaveRadius = 3.5f;
    [Tooltip("Brillo naranja y chispas en el centro del impacto.")]
    [SerializeField] bool slamGlow = true;
    [SerializeField] Color slamGlowColor = new Color(1f, 0.62f, 0.2f, 1f);
    [SerializeField] int slamEmbers = 14;
    [Tooltip("Tamano del crater, segundos que se queda y segundos que tarda en desaparecer.")]
    [FormerlySerializedAs("crackSize")]
    [SerializeField] float craterSize = 2.4f;
    [SerializeField] float crackHold = 1.5f;
    [SerializeField] float crackFade = 1.5f;

    [Header("Proyectiles en 360 grados")]
    [SerializeField] EnemyProjectile projectilePrefab;
    [Tooltip("Opcional: de donde salen (vacio = el centro del jefe).")]
    [SerializeField] Transform muzzle;
    [Tooltip("Cuantas lineas alrededor (siempre a la misma distancia entre ellas).")]
    [SerializeField, Range(3, 24)] int rays = 8;
    [Tooltip("Rafagas seguidas (al azar entre los dos). Cada una gira las lineas.")]
    [SerializeField] Vector2Int volleys = new Vector2Int(1, 3);
    [SerializeField] float rangedCharge = 0.9f;
    [SerializeField] float rangedBetween = 0.45f;
    [Tooltip("Largo y ancho de cada rectangulo de aviso.")]
    [SerializeField] float rangedTelegraphLength = 9f;
    [SerializeField] float rangedTelegraphWidth = 0.6f;
    [SerializeField] float projectileSpeed = 8f;
    [Tooltip("Marcado: la primera rafaga siempre tiene una linea apuntando al jugador.")]
    [SerializeField] bool firstVolleyAimsAtPlayer = true;

    [Header("Invocacion")]
    [Tooltip("Prefabs de enemigos que puede invocar (Muerte, Arlequin...).")]
    [SerializeField] Enemy[] summonPool;
    [SerializeField] Vector2Int summonCount = new Vector2Int(2, 3);
    [Tooltip("Maximo de enemigos invocados vivos a la vez.")]
    [SerializeField] int maxMinions = 4;
    [Tooltip("Segundos con los brazos arriba.")]
    [SerializeField] float summonCast = 0.8f;
    [Tooltip("Segundos que se ve el circulo antes de que aparezca cada enemigo.")]
    [SerializeField] float summonTelegraph = 0.6f;
    [Tooltip("A que distancia del jefe aparecen (minimo, maximo).")]
    [SerializeField] Vector2 summonRadius = new Vector2(2.5f, 5f);
    [SerializeField] float summonMinDistanceFromPlayer = 2.5f;
    [Tooltip("Segundos antes de poder volver a invocar.")]
    [SerializeField] float summonCooldown = 8f;

    [Header("Saco")]
    [SerializeField] BossSack sack;
    [Tooltip("Opcional: de donde sale el saco (vacio = un poco encima del jefe).")]
    [SerializeField] Transform sackHand;
    [Tooltip("Radio del circulo: si el jugador esta dentro cuando cae el saco, queda atrapado.")]
    [SerializeField] float sackRadius = 1.6f;
    [SerializeField] float sackWindup = 0.9f;
    [SerializeField] float sackFlightTime = 0.55f;
    [SerializeField] float sackReturnTime = 0.5f;
    [SerializeField, Range(0f, 1f)] float sackLandShake = 0.45f;
    [Tooltip("Si el saco falla: segundos que el jefe queda 'vendido' (aturdido y sin atacar).")]
    [SerializeField] float stunTime = 2.5f;
    [Tooltip("Dano extra mientras esta aturdido (1,5 = 50% mas).")]
    [SerializeField] float vulnerableDamageMultiplier = 1.5f;

    [Header("Segunda vida (la rabia es la segunda fase)")]
    [Tooltip("Marcado: la primera fase dura hasta vaciar la vida. Al llegar a 0 parece morir (zoom, temblor, parpadeo), " +
             "pero se levanta gritando con rabia y la vida se llena de nuevo para la segunda fase. " +
             "Desmarcado: se enoja a mitad de vida (Enrage At) como antes.")]
    [SerializeField] bool twoPhases = true;
    [Tooltip("Segundos de 'falsa muerte' (temblor y parpadeo) antes de levantarse.")]
    [SerializeField] float fakeDeathTime = 1.6f;
    [Tooltip("Silencio con el jefe quieto antes del grito (suspenso).")]
    [SerializeField] float fakeDeathPause = 0.6f;
    [Tooltip("Segundos que tarda la barra de vida en llenarse de nuevo mientras grita.")]
    [SerializeField] float refillTime = 2.4f;
    [Tooltip("Zoom de la camara durante la falsa muerte y el grito (menos = mas cerca).")]
    [SerializeField] float phaseZoom = 0.7f;

    [Header("Resistencia (para que la pelea dure)")]
    [Tooltip("Multiplica el dano que recibe (1 = normal, 0.5 = la mitad).")]
    [SerializeField] float damageTaken = 1f;
    [Tooltip("Multiplica el dano que recibe cuando esta con rabia (encima del anterior).")]
    [SerializeField] float rageDamageTaken = 0.65f;
    [Tooltip("Dano maximo por golpe, aunque el jugador tenga muchas mejoras de ataque.")]
    [SerializeField, Min(1)] int maxDamagePerHit = 2;
    [Tooltip("Dano maximo por golpe cuando esta aturdido (vendido despues del saco).")]
    [SerializeField, Min(1)] int maxDamagePerVulnerableHit = 3;

    [Header("Respiracion (quieto y aturdido)")]
    [Tooltip("Cuanto se estira y aplasta al respirar.")]
    [SerializeField] float breatheAmount = 0.045f;
    [Tooltip("Segundos por respiracion (mas = mas lenta).")]
    [SerializeField] float breatheTime = 1.3f;
    [Tooltip("Aturdido respira mas marcado y un poco mas rapido.")]
    [SerializeField] float stunnedBreatheBoost = 1.6f;

    [Header("Ojos")]
    [Tooltip("Opcional: punto de los ojos. Vacio = los busca solo en cada pose (los pixeles rojos). Para eso, " +
             "activa Read/Write en la importacion de los sprites del jefe.")]
    [SerializeField] Transform eyes;
    [SerializeField] Color eyeColor = new Color(1f, 0.12f, 0.1f, 1f);
    [SerializeField] float eyeGlowSize = 0.9f;
    [Tooltip("Tamano del destello ('chin') al empezar cada ataque.")]
    [SerializeField] float eyeFlashSize = 2.4f;
    [Tooltip("Si no puede leer el dibujo (Read/Write apagado): posicion de los ojos como fraccion del sprite " +
             "(X desde la izquierda con el jefe mirando a la izquierda, Y desde abajo).")]
    [SerializeField] Vector2 eyeFallback = new Vector2(0.47f, 0.58f);

    [Header("Rabia: variantes de ataque")]
    [Tooltip("Probabilidad de encadenar otro ataque justo despues de invocar.")]
    [SerializeField, Range(0f, 1f)] float rageComboSummonChance = 0.7f;
    [Tooltip("Proyectiles: probabilidad de rafaga apuntada (uno tras otro) en vez de los de 360 grados.")]
    [SerializeField, Range(0f, 1f)] float rageAimedChance = 0.5f;
    [SerializeField] Vector2Int aimedShots = new Vector2Int(4, 6);
    [Tooltip("Carga y lanzamiento de cada proyectil de la rafaga apuntada.")]
    [SerializeField] float aimedCharge = 0.28f;
    [SerializeField] float aimedRelease = 0.16f;
    [SerializeField] float aimedSpread = 6f;
    [Tooltip("Los proyectiles de 360 grados cargan mas rapido con rabia.")]
    [SerializeField, Range(0.2f, 1f)] float rageRangedChargeMultiplier = 0.65f;
    [Tooltip("Saco: probabilidad de recuperarse rapido y lanzarlo otra vez.")]
    [SerializeField, Range(0f, 1f)] float rageSackRepeatChance = 0.5f;
    [Tooltip("Segundos del falso 'vendido' antes del segundo saco.")]
    [SerializeField] Vector2 fakeStunTime = new Vector2(0.5f, 0.9f);
    [Header("Rabia: golpes en ondas (variante del golpe al suelo)")]
    [Tooltip("Probabilidad de que el golpe al suelo con rabia sea la version de ondas: golpea varias veces " +
             "y salen areas en 360 grados, una onda tras otra cada vez mas lejos ('pum pum pum').")]
    [SerializeField, Range(0f, 1f)] float rageWaveChance = 0.5f;
    [SerializeField] Vector2Int waveCount = new Vector2Int(4, 5);
    [Tooltip("Radio de la primera onda y distancia entre ondas.")]
    [SerializeField] float waveFirstRadius = 1.8f;
    [SerializeField] float waveSpacing = 1.7f;
    [Tooltip("Radio de cada area (circulo) de la onda.")]
    [SerializeField] float waveAreaRadius = 0.9f;
    [Tooltip("Aviso de cada onda antes de explotar, y tiempo entre una onda y la siguiente.")]
    [SerializeField] float waveTelegraph = 0.6f;
    [SerializeField] float waveInterval = 0.32f;
    [Tooltip("Separacion entre areas de una misma onda (1 = se tocan; mas = huecos).")]
    [SerializeField, Range(0.8f, 2.5f)] float waveAreaGap = 1.25f;

    [Tooltip("Golpes extra del combo de golpe al suelo con rabia.")]
    [SerializeField] int rageExtraSlams = 1;

    [Header("Rabia: mas grande y mas rapido")]
    [Tooltip("Tamano del jefe con rabia (1 = igual).")]
    [SerializeField] float rageScale = 1.15f;
    [Tooltip("Velocidad al caminar con rabia (casi trotando).")]
    [SerializeField] float rageMoveSpeedMultiplier = 1.7f;
    [Tooltip("Duracion de cada paso con rabia (menos = pasos mas rapidos).")]
    [SerializeField, Range(0.2f, 1f)] float rageStepTimeMultiplier = 0.55f;
    [Tooltip("Squash & stretch de los pasos con rabia (menos = mas corto, como trotando).")]
    [SerializeField, Range(0.2f, 1.5f)] float rageStepSquashMultiplier = 0.75f;

    [Header("Rabia: tu propio aura (opcional)")]
    [Tooltip("Cuadros del aura DETRAS del jefe (dibujados en el MISMO lienzo, PPU y pivot que los sprites del jefe). Se repiten en bucle.")]
    [SerializeField] Sprite[] auraBackFrames;
    [Tooltip("Cuadros del aura DELANTE del jefe (opcional, mas transparentes: llamas que pasan por encima).")]
    [SerializeField] Sprite[] auraFrontFrames;
    [SerializeField] float auraFps = 12f;
    [Tooltip("El aura (cuadros, brillo, anillo y llamas) solo aparece mientras grita con rabia; " +
             "lo que se queda todo el tiempo son las brasas que suben y el brillo de los ojos.")]
    [SerializeField] bool auraOnlyWhileRoaring = true;
    [Tooltip("Segundos que tarda el aura en desaparecer despues del grito.")]
    [SerializeField] float auraFadeOut = 0.6f;
    [Tooltip("Humo saliendo de la cabeza durante toda la rabia.")]
    [SerializeField] bool rageHeadSmoke = false;
    [Tooltip("Transparencia del aura de atras y de adelante (1 = como el dibujo).")]
    [SerializeField, Range(0f, 1f)] float auraBackAlpha = 0.55f;
    [SerializeField, Range(0f, 1f)] float auraFrontAlpha = 0.4f;
    [Tooltip("Ajuste de posicion y tamano de los cuadros del aura respecto al sprite del jefe (para encajarla).")]
    [SerializeField] Vector2 auraFrameOffset = Vector2.zero;
    [SerializeField] float auraFrameScale = 1f;
    [Tooltip("Brillo suave alrededor del aura (una copia mas grande y transparente detras de cada capa).")]
    [SerializeField] bool auraLayerGlow = true;
    [SerializeField, Range(0f, 1f)] float auraGlowAlpha = 0.22f;
    [SerializeField] float auraGlowScale = 1.06f;
    [SerializeField] Color auraGlowColor = new Color(1f, 0.6f, 0.3f, 1f);
    [Tooltip("Material del brillo (por ejemplo uno ADITIVO). Vacio = sin luz normal.")]
    [SerializeField] Material auraGlowMaterial;
    [Tooltip("Brasas brillantes que suben desde los pies junto con el ki y se desvanecen al subir.")]
    [SerializeField] bool auraEmbers = true;
    [SerializeField] float emberRate = 16f;
    [Tooltip("Ancho de la zona de los pies de donde salen.")]
    [SerializeField] float emberAreaWidth = 2.6f;
    [SerializeField] Vector2 emberRiseSpeed = new Vector2(1.2f, 2.4f);
    [SerializeField] Vector2 emberLife = new Vector2(1f, 1.6f);
    [Tooltip("Tamano del punto brillante y de su halo.")]
    [SerializeField] float emberSize = 0.09f;
    [SerializeField] float emberGlowSize = 0.4f;
    [SerializeField] Color emberColor = new Color(1f, 0.85f, 0.5f, 1f);
    [SerializeField] Color emberGlowColor = new Color(1f, 0.45f, 0.15f, 0.45f);
    [Tooltip("Material del aura y las llamas (por ejemplo uno ADITIVO para que brillen). Vacio = sin luz normal.")]
    [SerializeField] Material auraMaterial;
    [Tooltip("Tus propios sprites de llama para las particulas (se elige uno al azar). Vacio = generadas.")]
    [SerializeField] Sprite[] flameSprites;
    [Tooltip("Particulas de llama ademas del aura dibujada (desmarca si tu aura ya es suficiente).")]
    [SerializeField] bool flameParticles = true;
    [Tooltip("Anillo de energia en el piso, a sus pies.")]
    [SerializeField] bool groundRing = true;
    [SerializeField] Color groundRingColor = new Color(1f, 0.35f, 0.1f, 0.7f);
    [SerializeField] float groundRingSize = 3.2f;

    [Header("Poses (sprites)")]
    [Tooltip("Quieto (BOSS_IDLE). Vacio = el sprite que ya tenga el SpriteRenderer.")]
    [SerializeField] Sprite idleSprite;
    [Tooltip("Dando el paso (opcional; vacio = Idle).")]
    [SerializeField] Sprite stepSprite;
    [Tooltip("Paso completado, al pisar (opcional; vacio = Idle).")]
    [SerializeField] Sprite stepDoneSprite;
    [Tooltip("Golpe al suelo: carga (BOSS_MELEE-A), intermedio (opcional) y golpe (BOSS_MELEE-B).")]
    [SerializeField] Sprite meleeChargeSprite;
    [SerializeField] Sprite meleeInBetweenSprite;
    [SerializeField] Sprite meleeStrikeSprite;
    [Tooltip("Proyectiles: carga (BOSS_DIST-A), intermedio (opcional) y disparo (BOSS_DIST-B).")]
    [SerializeField] Sprite rangedChargeSprite;
    [SerializeField] Sprite rangedInBetweenSprite;
    [SerializeField] Sprite rangedReleaseSprite;
    [Tooltip("Saco: carga (BOSS_SACO-A) y lanzamiento, sin saco en la espalda (BOSS_SACO-B).")]
    [SerializeField] Sprite sackChargeSprite;
    [FormerlySerializedAs("throwSprite")]
    [SerializeField] Sprite sackThrowSprite;
    [Tooltip("Aturdido cuando falla el saco (vacio = el de lanzamiento, que no tiene saco).")]
    [SerializeField] Sprite stunnedSprite;
    [Tooltip("Grito: entrada, rabia e invocacion (BOSS_ROAR).")]
    [FormerlySerializedAs("summonSprite")]
    [SerializeField] Sprite roarSprite;
    [Tooltip("Segundos que se ve cada pose intermedia.")]
    [SerializeField] float inBetweenTime = 0.08f;

    [Header("Pasos (caminar)")]
    [Tooltip("Segundos que dura cada paso (mas = mas lento y pesado).")]
    [SerializeField] float stepTime = 0.95f;
    [Tooltip("Parte del paso en la que avanza (el resto se queda plantado tras pisar).")]
    [SerializeField, Range(0.2f, 0.9f)] float stepMoveFraction = 0.55f;
    [Tooltip("Cuanto se estira al levantar el pie y cuanto se aplasta al pisar.")]
    [SerializeField] float stepStretch = 0.1f;
    [SerializeField] float stepSquash = 0.24f;
    [Tooltip("Temblor de camara en cada pisada (minimo).")]
    [SerializeField, Range(0f, 0.5f)] float stepShake = 0.06f;
    [SerializeField] float stepDust = 0.8f;
    [Tooltip("Separacion de los pies (para el polvo).")]
    [SerializeField] float footSpread = 0.6f;

    [Header("Grito (entrada, rabia e invocacion)")]
    [SerializeField] float roarTime = 1.1f;
    [SerializeField, Range(0f, 1f)] float roarShake = 0.55f;
    [Tooltip("Ondas expansivas (anillos), su radio final y cuanto tardan en crecer.")]
    [SerializeField] int shockwaves = 2;
    [SerializeField] float shockwaveRadius = 7f;
    [SerializeField] float shockwaveTime = 0.6f;
    [SerializeField] Color shockwaveColor = new Color(1f, 1f, 1f, 0.75f);
    [Tooltip("Nubes disparadas en direcciones radiales (8 = cada 45 grados).")]
    [SerializeField] int roarClouds = 8;
    [SerializeField] float cloudSpeed = 6f;
    [SerializeField] float cloudSize = 1f;
    [SerializeField] Color cloudColor = new Color(0.86f, 0.8f, 0.78f, 0.85f);
    [Tooltip("Piedras que salen del jefe y piedritas que caen del techo.")]
    [SerializeField] int roarRocks = 10;
    [SerializeField] int roarDebris = 8;
    [Tooltip("Segundos que el jugador queda aturdido (0 = no aturde) y empujon hacia atras.")]
    [SerializeField] float roarStunTime = 0.7f;
    [Tooltip("Distancia a la que aturde (0 = toda la sala).")]
    [SerializeField] float roarStunRadius = 0f;
    [SerializeField] float roarPush = 4f;

    [Header("Rabia")]
    [Tooltip("Aura alrededor del jefe cuando se enoja (despues de su grito de rabia).")]
    [SerializeField] Color rageColor = new Color(1f, 0.2f, 0.15f, 1f);
    [Tooltip("Brillo oscuro de fondo (tamano).")]
    [SerializeField] float rageAuraSize = 4.5f;
    [Tooltip("Llamas (ki) que brotan del cuerpo: cuantas por segundo, tamano y velocidad de subida.")]
    [SerializeField] float flameRate = 45f;
    [SerializeField] float flameSize = 0.7f;
    [SerializeField] float flameSpeed = 2.6f;
    [SerializeField] Color flameStart = new Color(1f, 0.9f, 0.45f, 0.95f);
    [SerializeField] Color flameMid = new Color(1f, 0.35f, 0.1f, 0.8f);
    [SerializeField] Color flameEnd = new Color(0.55f, 0.02f, 0.05f, 0f);
    [Tooltip("Parte de las llamas que va por delante del jefe (el resto por detras).")]
    [SerializeField, Range(0f, 1f)] float flameFront = 0.25f;
    [Tooltip("Tinte del sprite cuando esta enojado (blanco = sin tinte).")]
    [SerializeField] Color enragedTint = new Color(1f, 0.86f, 0.86f, 1f);
    [Tooltip("Humo/polvo semitransparente saliendo de la cabeza: cada cuantos segundos y color.")]
    [SerializeField] float headSmokeEvery = 0.14f;
    [SerializeField] Color headSmokeColor = new Color(0.7f, 0.62f, 0.62f, 0.35f);
    [Tooltip("Opcional: punto de la cabeza (vacio = parte de arriba del sprite).")]
    [SerializeField] Transform head;

    [Header("Efectos: sprites opcionales (vacio = generados por codigo)")]
    [Tooltip("Crater del golpe al suelo (vacio = generado).")]
    [SerializeField] Sprite crackSprite;
    [SerializeField] Sprite[] rockSprites;
    [SerializeField] Sprite cloudSprite;
    [SerializeField] Sprite shockwaveSprite;
    [Tooltip("Orden de la grieta respecto al jefe (negativo = debajo del jefe y del jugador).")]
    [SerializeField] int groundOrderOffset = -5;

    [Header("Entrada (cinematica al entrar a la sala)")]
    [Tooltip("Marcado: al entrar, la camara enfoca al jefe con barras negras, ruge y empieza la pelea.")]
    [SerializeField] bool playIntro = true;
    [SerializeField, Range(0.3f, 1f)] float introZoom = 0.6f;
    [Tooltip("Segundos (reales) desde que empieza el enfoque hasta que ruge.")]
    [SerializeField] float introRoarDelay = 0.6f;
    [Tooltip("Segundos (reales) que se queda mirando al jefe despues de rugir.")]
    [SerializeField] float introHold = 1.1f;
    [SerializeField, Range(0f, 1f)] float introRoarShake = 0.6f;
    [Tooltip("Segundos (reales) que tarda la barra de vida en aparecer con fade in, DESPUES de quitarse la cinematica. La pelea empieza al terminar.")]
    [SerializeField] float barFadeIn = 0.6f;

    [Header("Derrota (cinematica hasta la explosion)")]
    [SerializeField, Range(0.3f, 1f)] float defeatZoom = 0.55f;
    [SerializeField, Range(0f, 1f)] float defeatHitShake = 0.7f;
    [SerializeField] float defeatHitStop = 0.15f;
    [Tooltip("Camara lenta al principio de la muerte.")]
    [SerializeField, Range(0.05f, 1f)] float defeatSlowScale = 0.35f;
    [Tooltip("Segundos (reales) de camara lenta.")]
    [SerializeField] float defeatSlowTime = 1f;
    [Tooltip("Segundos (reales) temblando, estirandose y parpadeando cada vez mas fuerte antes de explotar.")]
    [SerializeField] float buildUpTime = 2.4f;
    [Tooltip("Temblor maximo al final (unidades), giro maximo (grados) y squash & stretch maximo.")]
    [SerializeField] float maxShakeOffset = 0.12f;
    [SerializeField] float maxShakeRotation = 9f;
    [SerializeField] float maxPulseStretch = 0.28f;
    [Tooltip("Parpadeos blancos por segundo al empezar y justo antes de explotar.")]
    [SerializeField] Vector2 blinkSpeed = new Vector2(3f, 20f);
    [SerializeField] float explosionScale = 2.6f;
    [Tooltip("Tamano de la nube grande de la explosion final (0 = sin nube).")]
    [SerializeField] float bossPoofScale = 3.5f;
    [Tooltip("Tamano de la nube de polvo donde aparece cada esbirro invocado.")]
    [SerializeField] float summonPoofScale = 1.5f;
    [SerializeField, Range(0f, 1f)] float explosionShake = 1f;
    [Tooltip("Segundos (reales) despues de la explosion antes del fundido a negro.")]
    [SerializeField] float afterExplosion = 0.9f;

    Mode mode = Mode.Idle;
    Attack lastAttack = Attack.None;
    bool started;
    bool introDone;
    bool vulnerable;
    Room room;
    Sprite baseSprite;
    float nextSummonTime;

    // Pasos y squash & stretch
    bool walkingNow;
    float stepPhase;
    bool stepLanded;
    float walkStretch, poseTarget, poseStretch, punch, punchVel;
    Vector2 jitter;
    bool roaring;

    // Rabia
    bool rageTriggered, pendingRage, rageOn;
    SpriteRenderer auraGlow;
    float auraAlpha;
    Coroutine headSmoke;
    Material litMaterial;
    float damageCarry;
    bool phaseShifting;
    float breatheWeight, breathePhase;
    float flameAccum;
    SpriteRenderer auraBack, auraFront, auraRing, auraBackGlow, auraFrontGlow;
    float auraFrameTime;
    float emberAccum;
    bool warnedUnreadable;
    SpriteRenderer eyeGlow, eyeCore, eyeFlare;
    float eyeChin = -1f;
    readonly Dictionary<Sprite, Vector2?> eyeCache = new Dictionary<Sprite, Vector2?>();
    readonly List<Enemy> minions = new List<Enemy>();
    [Header("VFX con brillo (rayos rojos, luz global)")]
    [SerializeField] Color boltColor = new Color(1f, 0.18f, 0.12f);
    [Tooltip("Subida de la luz global al gritar.")]
    [SerializeField] float roarGlobalFlash = 0.3f;
    [Tooltip("Subida de la luz global al explotar (derrota).")]
    [SerializeField] float defeatGlobalFlash = 0.5f;
    [SerializeField] int defeatRocks = 18;
    [Tooltip("Temblor extra de camara en la explosion final.")]
    [SerializeField] float defeatExtraShake = 0.8f;

    void ChargeBolts(Vector2 target, float duration)
    {
        HitFx.Crackle(() => FocusPoint, 1.6f, boltColor, duration, 18f, () => !defeated);
        HitFx.Crackle(() => target, Mathf.Max(0.8f, slamRadius * 0.8f), boltColor, duration, 7f, () => !defeated);
        HitFx.ChargeLight(transform, Vector2.up * 1f, boltColor, 2.4f, 4.5f, duration, () => !defeated, 0.45f);
    }

    // Impacto del golpe: rayo que cae sobre el area roja + rayos que se extienden por el suelo
    void SlamBolts(Vector2 center, float radius)
    {
        HitFx.Strike(center, boltColor, 1.5f, true);
        HitFx.BoltBurst(center, radius, boltColor, 7, 0.3f, 0.07f);
        LightingDirector.Pulse(1f, 0.2f, 0.3f);
    }

    // Golpes en ondas: un rayo por cada area roja, uno tras otro (pum pum pum)
    IEnumerator StrikeSpots(List<Vector2> spots)
    {
        for (int i = 0; i < spots.Count && !defeated; i++)
        {
            HitFx.Strike(spots[i], boltColor, 1f, i % 3 == 0);
            yield return WaitReal(0.035f);
        }
    }

    readonly List<TelegraphHandle> telegraphs = new List<TelegraphHandle>();

    public bool IsDone => defeated;
    protected override bool ContactKills => contactKills;
    bool Enraged => twoPhases ? rageOn : health <= maxHealth * enrageAt;
    float Pace => Enraged ? enragedPace : 1f;

    // ---------- Ciclo de vida ----------
    protected override void Awake()
    {
        shortStartStatic = shortIntroMusicStart;
        base.Awake();
        homePos = transform.position;
        visualOffsetX = sr != null ? sr.bounds.center.x - transform.position.x : 0f;
        PrepareIntroHidden();
        room = GetComponentInParent<Room>();
        if (sr != null)
        {
            baseSprite = sr.sprite;
            litMaterial = sr.sharedMaterial;
            if (idleSprite != null) sr.sprite = idleSprite;
        }
        // Sin balanceo al caminar: el movimiento lo da el squash & stretch de cada paso
        if (juice != null) { juice.SetMoveLoopScale(0f, 0f, 0f); juice.Configure(null, false, false); }   // sin balanceo
        BuildEyes();
        var stepper = GetComponentInChildren<SpriteStepAnimator>(true);
        if (stepper != null) stepper.enabled = false;
        BuildAura();
    }

    Sprite IdleSprite => idleSprite != null ? idleSprite : baseSprite;

    protected override void OnEnable()
    {
        base.OnEnable();
        Active = this;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (Active == this) Active = null;
    }

    /// La llama Room cuando el jugador entra (o reaparece): empieza la pelea si no habia empezado.
    public void Begin()
    {
        if (started || defeated) return;
        started = true;

        // Entrada: enfoque al jefe, rugido y despues la pelea (el cerebro espera mientras dura la cinematica)
        var cinematic = RoomCompleteCinematic.Instance;
        introDone = false;
        bool full = cinematicIntro && !(fullIntroOnlyFirstTime && fullIntroSeen);
        if (playIntro && cinematicIntro && cinematic != null && room != null &&
            cinematic.BeginFocus(full ? room.CameraPosition : FocusPoint, full ? 1f : introZoom, 0f, 0f))
            StartCoroutine(CinematicIntro(cinematic, full));
        else if (playIntro && cinematic != null && cinematic.BeginFocus(FocusPoint, introZoom, 0f, 0f))
            StartCoroutine(IntroRoutine(cinematic));
        else
            StartCoroutine(ShowBarThenFight());

        StartCoroutine(Brain());
    }

    // La camara apunta al dibujo del jefe (no a los pies ni al objeto raiz)
    Vector3 FocusPoint => sr != null ? sr.bounds.center : (body != null ? body.bounds.center : transform.position);

    void ShowBar()
    {
        var bar = BossHealthBar.Get();
        bar.Show(bossName, barFadeIn);
        bar.SetValue((float)health / maxHealth);
    }

    // La barra aparece con fade in y, cuando termina, empieza la pelea
    IEnumerator ShowBarThenFight()
    {
        ShowBar();
        yield return WaitReal(barFadeIn);
        introDone = true;
    }

    // ======================= Intro cinematica sincronizada con la musica =======================
    [Header("Intro cinematica (sincronizada con la musica del jefe)")]
    [Tooltip("Cae del techo: golpes, derrumbe, caida en silueta, pasos, grito. Los tiempos son segundos de la cancion.")]
    [SerializeField] bool cinematicIntro = true;
    [Tooltip("La intro larga solo la primera vez de la partida; al reintentar: grito corto y la musica arranca cerca del final.")]
    [SerializeField] bool fullIntroOnlyFirstTime = true;
    [Tooltip("Segundo de la cancion desde el que suena al reintentar (intro corta).")]
    [SerializeField] float shortIntroMusicStart = 20.6f;
    [Tooltip("Sprite cayendo (vacio = el actual).")]
    [SerializeField] Sprite fallSprite;
    [Tooltip("Sprite al tocar el suelo.")]
    [SerializeField] Sprite landSprite;
    [Tooltip("Sprites de los pasos de la intro (se alternan). Vacio = los pasos normales.")]
    [SerializeField] Sprite[] introStepSprites;
    [Tooltip("Golpes en el techo (pum... pum... PUM). El ultimo rompe el techo.")]
    [SerializeField] float[] ceilingHits = { 4f, 8f, 13.4f };
    [SerializeField] float collapseDuration = 3.2f;
    [SerializeField] int collapseRocks = 50;
    [SerializeField] float collapseShake = 0.22f;
    [SerializeField] float fallStart = 16.9f;
    [SerializeField] float fallTime = 0.5f;
    [Tooltip("Desde que altura cae (unidades sobre el suelo).")]
    [SerializeField] float fallHeight = 9f;
    [Tooltip("Donde cae respecto a su posicion final (cae a la derecha y camina hasta el centro).")]
    [SerializeField] Vector2 landOffset = new Vector2(2.4f, 0f);
    [Tooltip("Stretch al caer (+) y squash al tocar el suelo (-).")]
    [SerializeField] float fallStretch = 0.3f;
    [SerializeField] float landSquash = -0.5f;
    [SerializeField] float landShake = 0.65f;
    [Tooltip("Pasos en los 'tic' de la cancion (cada 0.74 s desde 18.51).")]
    [SerializeField] float firstStep = 18.51f;
    [SerializeField] float stepInterval = 0.74f;
    [SerializeField] int stepCount = 4;
    [Tooltip("Silueta negra -> color, entre estos segundos.")]
    [SerializeField] Vector2 revealWindow = new Vector2(18.3f, 21.2f);
    [Tooltip("Zoom al jefe (ya en el centro, listo para gritar).")]
    [SerializeField] float focusTime = 21.25f;
    [SerializeField] float introRoarAt = 21.85f;
    [Tooltip("Explosion de instrumentos = empieza la pelea (flash blanco de la luz global).")]
    [SerializeField] float battleStart = 23.23f;
    [SerializeField] float battleFlash = 1.4f;
    [SerializeField] float battleFlashRise = 0.3f;
    [SerializeField] float battleFlashFade = 1.4f;

    [Header("Foco del techo (se queda toda la pelea)")]
    [Tooltip("Luz del techo (cono hacia abajo). Vacio = se crea sola.")]
    [SerializeField] Light2D ceilingSpot;
    [Tooltip("Circulo de luz en el suelo. Vacio = se crea solo.")]
    [SerializeField] Light2D floorPool;
    [SerializeField] Color spotColor = new Color(1f, 0.93f, 0.8f);
    [SerializeField] float spotIntensity = 1.6f;
    [SerializeField] float poolIntensity = 1.1f;
    [SerializeField] float poolRadius = 3.4f;
    [SerializeField] float spotAngle = 70f;
    [Tooltip("Donde queda el foco respecto a la posicion del jefe en la escena (por defecto: donde cae, un poco a la derecha). " +
             "Solo para el foco que se crea solo; si asignas tus propias luces, se quedan donde las pongas.")]
    [SerializeField] Vector2 spotOffset = new Vector2(2.4f, 0f);
    [Tooltip("Al terminar de caminar, el foco se corre hasta el jefe.")]
    [SerializeField] bool spotFollowsBoss = false;

    [Header("Intro: camara, rocas y humo")]
    [Tooltip("Zoom al jugador en el primer golpe del techo.")]
    [SerializeField] float playerZoom = 0.72f;
    [Tooltip("Zoom a donde va a caer el jefe (segundo golpe).")]
    [SerializeField] float waitZoom = 0.78f;
    [SerializeField] float collapseZoom = 0.85f;
    [Tooltip("Zoom siguiendo al jefe mientras cae y camina.")]
    [SerializeField] float followZoom = 0.68f;
    [Tooltip("Tamano del jefe al caer (crece hasta 1 mientras camina: viene desde atras del humo).")]
    [SerializeField] float introStartScale = 0.72f;
    [Tooltip("Rocas en el primer y en el ultimo golpe del techo (van subiendo).")]
    [SerializeField] Vector2Int hitRocks = new Vector2Int(8, 26);
    [SerializeField] float smokeEvery = 0.05f;
    [SerializeField] Vector2 smokeArea = new Vector2(2.2f, 1.4f);
    [SerializeField] Vector2 smokeSize = new Vector2(2.4f, 4.2f);
    [SerializeField] Vector2 smokeLife = new Vector2(3.5f, 5.5f);
    [SerializeField, Range(0f, 1f)] float smokeAlpha = 0.55f;
    [Tooltip("Segundos que sigue saliendo humo despues de la caida.")]
    [SerializeField] float smokeAfterFall = 1.2f;

    Vector2 homePos;
    float visualOffsetX;
    bool spotsAuto;

    static bool fullIntroSeen;
    static float shortStartStatic = 20.6f;
    float introClockStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetIntroFlag()
    {
        fullIntroSeen = false;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnAnySceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnAnySceneLoaded;
    }

    static void OnAnySceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => fullIntroSeen = false;

    /// Segundo de la cancion del jefe en el que debe arrancar al entrar a su sala (0 = desde el inicio).
    public static float MusicStartOffset => fullIntroSeen ? shortStartStatic : 0f;

    // Reloj = posicion de la cancion (si suena la del jefe); si no, tiempo real desde que empezo la intro
    float IntroClock(float offset)
    {
        var am = AudioManager.Instance;
        if (am != null && am.CurrentMusic == MusicId.Boss && am.IsMusicPlaying) return am.MusicTime;
        return offset + Time.unscaledTime - introClockStart;
    }

    IEnumerator WaitClock(float t, float offset)
    {
        while (IntroClock(offset) < t) yield return null;
    }

    void SetBossPosition(Vector2 p)
    {
        rb.position = p;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    IEnumerator CinematicIntro(RoomCompleteCinematic cinematic, bool full)
    {
        introClockStart = Time.unscaledTime;
        float offset = full ? 0f : shortIntroMusicStart;
        Vector2 home = homePos;
        Vector2 land = home + landOffset;
        if (sr != null) sr.color = full ? Color.black : Color.white;

        if (full)
        {
            fullIntroSeen = true;
            SetBossPosition(land + Vector2.up * fallHeight);           // escondido arriba, fuera de la vista
            EnsureSpotLights(home, false);

            // pum... pum... PUM! (cada vez mas piedras) y la camara: jugador -> donde va a caer
            for (int i = 0; i < ceilingHits.Length; i++)
            {
                yield return WaitClock(ceilingHits[i], offset);
                bool last = i == ceilingHits.Length - 1;
                float k = ceilingHits.Length > 1 ? i / (float)(ceilingHits.Length - 1) : 1f;
                Sfx.Play(last ? SfxId.BossCeilingBreak : SfxId.BossCeilingHit, home + Vector2.up * 3f, Mathf.Lerp(0.55f, 1f, k));
                if (GameFeel.Instance != null) GameFeel.Instance.AddShake(Mathf.Lerp(0.18f, 0.5f, k), Vector2.down);
                int rocks = Mathf.RoundToInt(Mathf.Lerp(hitRocks.x, hitRocks.y, k));
                for (int r = 0; r < rocks; r++)
                    SpawnRock(ClampToRoom(land + Random.insideUnitCircle * Mathf.Lerp(2.5f, 4.5f, Random.value), 0.8f),
                              Random.insideUnitCircle * 0.3f, Random.Range(6f, 10f), 0f, sr.sortingOrder + 3,
                              Random.Range(0f, 0.45f), Random.value < 0.2f ? Random.Range(0.9f, 1.4f) : Random.Range(0.35f, 0.8f));

                if (i == 0) cinematic.MoveFocus(PlayerCenter, playerZoom, 0.8f);                  // primero: al jugador
                else if (!last) cinematic.MoveFocus(land + Vector2.up * 1.2f, waitZoom, 1.2f);    // luego: donde saldra
                else
                {
                    cinematic.MoveFocus(land + Vector2.up * 1f, collapseZoom, 0.5f);
                    StartCoroutine(CeilingCollapse(home, land, offset));
                }
            }

            // Cae en silueta negra (mas pequeno: viene desde atras del humo) y la camara lo sigue
            yield return WaitClock(fallStart, offset);
            if (juice != null) juice.SnapScale(introStartScale);
            SetPose(fallSprite != null ? fallSprite : IdleSprite);
            FaceDirection(Vector2.left);
            poseTarget = fallStretch;
            cinematic.FollowFocus(() => FocusPoint, followZoom, 6f);
            float t = 0f;
            Vector2 top = land + Vector2.up * fallHeight;
            while (t < fallTime)
            {
                t += Time.unscaledDeltaTime;
                float e = Mathf.Clamp01(t / fallTime);
                SetBossPosition(Vector2.LerpUnclamped(top, land, e * e));     // acelera al caer
                yield return null;
            }
            SetBossPosition(land);
            SetPose(landSprite != null ? landSprite : IdleSprite);
            poseTarget = 0f;
            Punch(landSquash);
            Sfx.Play(SfxId.BossLand, land);
            if (GameFeel.Instance != null) GameFeel.Instance.AddShake(landShake, Vector2.down);
            Vfx.Play(VfxKind.Dust, land + Vector2.right * footSpread, Vector2.up, 2f);
            Vfx.Play(VfxKind.Dust, land - Vector2.right * footSpread, Vector2.up, 2f);
            SpawnCrater(land);
            SpawnRocks(land, 10, 2f, 5f);
            StartCoroutine(Shockwave(land, slamShockwaveRadius, 0.4f));
            LightingDirector.Pulse(0.8f, 0.1f, 0.4f);

            // Pasos pesados con eco hasta el centro: crece y se revela el color
            StartCoroutine(RevealColor(offset));
            float walkStart = firstStep - stepInterval * 0.55f;
            float walkEnd = firstStep + (stepCount - 1) * stepInterval;
            for (int i = 0; i < stepCount; i++)
            {
                float stepAt = firstStep + i * stepInterval;
                yield return WaitClock(stepAt - stepInterval * 0.55f, offset);       // levanta el pie
                SetPose(introStepSprites != null && introStepSprites.Length > 0 ? introStepSprites[i % introStepSprites.Length] : stepSprite);
                poseTarget = 0.1f;
                Vector2 from = Vector2.Lerp(land, home, i / (float)stepCount);
                Vector2 to = Vector2.Lerp(land, home, (i + 1) / (float)stepCount);
                while (IntroClock(offset) < stepAt)
                {
                    float c = IntroClock(offset);
                    float k = Mathf.InverseLerp(stepAt - stepInterval * 0.55f, stepAt, c);
                    SetBossPosition(Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k)));
                    if (juice != null) juice.SnapScale(Mathf.Lerp(introStartScale, 1f, Mathf.InverseLerp(walkStart, walkEnd, c)));
                    yield return null;
                }
                SetBossPosition(to);
                SetPose(stepDoneSprite != null ? stepDoneSprite : IdleSprite);      // pisa
                poseTarget = 0f;
                Punch(-0.18f);
                Vfx.Play(VfxKind.Dust, to + Vector2.right * footSpread, Vector2.up, stepDust * 1.3f);
                Vfx.Play(VfxKind.Dust, to - Vector2.right * footSpread, Vector2.up, stepDust * 1.3f);
                if (GameFeel.Instance != null) GameFeel.Instance.AddShake(Mathf.Max(0.12f, stepShake * 2f), Vector2.down);
                StartCoroutine(EchoStep(to));
            }
            SetBossPosition(home);
            if (juice != null) juice.SnapScale(1f);
            SetPose(null);
            StartCoroutine(AlignSpotToBoss(0.5f));
        }
        else
        {
            SetBossPosition(home);
            if (juice != null) juice.SnapScale(1f);
            EnsureSpotLights(home, true);
            StartCoroutine(AlignSpotToBoss(0.01f));
        }

        // Ya en el centro: zoom de cerca y grito
        if (full)
        {
            yield return WaitClock(focusTime, offset);
            cinematic.FollowFocus(() => FocusPoint, introZoom, 4f);
        }
        yield return WaitClock(introRoarAt, offset);
        if (sr != null) sr.color = Color.white;
        FaceDirection(AimDir());
        StartRoar(false, introRoarShake);

        // Explosion de instrumentos: flash blanco progresivo de la luz global y empieza la pelea
        yield return WaitClock(battleStart - battleFlashRise, offset);
        LightingDirector.FlashGlobal(battleFlash, battleFlashFade, Color.white, battleFlashRise);
        yield return WaitClock(battleStart, offset);
        LightingDirector.Pulse(1.8f, 0.4f, 0.8f);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(0.5f);
        EndRoar();
        yield return cinematic.EndFocus(true);
        yield return ShowBarThenFight();
    }

    // Esconde al jefe antes de la intro larga (para que no se vea en su sitio antes de caer)
    void PrepareIntroHidden()
    {
        if (!playIntro || !cinematicIntro || (fullIntroOnlyFirstTime && fullIntroSeen) || rb == null) return;
        SetBossPosition(homePos + landOffset + Vector2.up * fallHeight);
        if (sr != null) sr.color = Color.black;
    }

    // El foco del techo se centra en el dibujo del jefe (su pivote no esta en el centro del sprite)
    IEnumerator AlignSpotToBoss(float time)
    {
        if (sr == null || !spotFollowsBoss || !spotsAuto) yield break;
        Vector3 spotFrom = ceilingSpot != null ? ceilingSpot.transform.position : Vector3.zero;
        Vector3 poolFrom = floorPool != null ? floorPool.transform.position : Vector3.zero;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / time));
            float x = sr.bounds.center.x;
            if (ceilingSpot != null) ceilingSpot.transform.position = new Vector3(Mathf.Lerp(spotFrom.x, x, k), spotFrom.y, spotFrom.z);
            if (floorPool != null) floorPool.transform.position = new Vector3(Mathf.Lerp(poolFrom.x, x, k), poolFrom.y, poolFrom.z);
            yield return null;
        }
        float fx = sr.bounds.center.x;
        if (ceilingSpot != null) ceilingSpot.transform.position = new Vector3(fx, spotFrom.y, spotFrom.z);
        if (floorPool != null) floorPool.transform.position = new Vector3(fx, poolFrom.y, poolFrom.z);
    }

    IEnumerator RevealColor(float offset)
    {
        while (IntroClock(offset) < revealWindow.y && !defeated)
        {
            float k = Mathf.InverseLerp(revealWindow.x, revealWindow.y, IntroClock(offset));
            if (sr != null) sr.color = Color.Lerp(Color.black, Color.white, k * k);
            yield return null;
        }
        if (sr != null) sr.color = Color.white;
    }

    IEnumerator EchoStep(Vector2 p)
    {
        Sfx.Play(SfxId.BossStep, p, 1f, 0.9f);
        yield return WaitReal(0.17f);
        Sfx.Play(SfxId.BossStep, p, 0.42f, 0.86f);
        yield return WaitReal(0.19f);
        Sfx.Play(SfxId.BossStep, p, 0.18f, 0.82f);
    }

    // Derrumbe: el foco se enciende, humo DENSO donde va a caer y lluvia de rocas de varios tamanos con temblor
    IEnumerator CeilingCollapse(Vector2 home, Vector2 land, float offset)
    {
        EnsureSpotLights(home, false);
        StartCoroutine(SpotOn(0.6f));
        LightingDirector.Pulse(0.9f, 0.15f, 0.6f);
        float t = 0f, nextRock = 0f, nextSmoke = 0f, nextShake = 0f;
        int rocks = 0;
        Sprite puff = cloudSprite != null ? cloudSprite : BossFxSprites.Puff;
        float pw = Mathf.Max(0.01f, puff.bounds.size.x);
        Vector2 smokeCenter = land + Vector2.up * 1.1f;
        float smokeUntil = fallStart + smokeAfterFall;                  // el humo sigue un poco despues de la caida
        while (t < collapseDuration || IntroClock(offset) < smokeUntil)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            bool collapsing = t < collapseDuration;
            if (collapsing)
            {
                float k = t / collapseDuration;
                nextRock -= dt;
                if (nextRock <= 0f && rocks < collapseRocks)
                {
                    nextRock = collapseDuration / Mathf.Max(1, collapseRocks) * Random.Range(0.4f, 1.6f);
                    rocks++;
                    Vector2 g = ClampToRoom(land + Random.insideUnitCircle * Mathf.Lerp(1.2f, 3.8f, Random.value), 0.8f);
                    SpawnRock(g, Random.insideUnitCircle * 0.4f, Random.Range(6f, 10f), 0f, sr.sortingOrder + 3, 0f,
                              Random.value < 0.25f ? Random.Range(1.2f, 1.9f) : Random.Range(0.4f, 1f));
                }
                nextShake -= dt;
                if (nextShake <= 0f && GameFeel.Instance != null)
                {
                    nextShake = 0.14f;
                    GameFeel.Instance.AddShake(collapseShake * (1f - k * 0.6f), Vector2.down);
                }
            }

            // Humo denso: muchas nubes grandes y semitransparentes encima del jefe (se ve su silueta a traves)
            nextSmoke -= dt;
            if (nextSmoke <= 0f)
            {
                nextSmoke = collapsing ? smokeEvery : smokeEvery * 2.2f;
                for (int n = 0; n < 2; n++)
                {
                    Vector2 p = smokeCenter + new Vector2(Random.Range(-smokeArea.x, smokeArea.x), Random.Range(-smokeArea.y, smokeArea.y));
                    float size = Random.Range(smokeSize.x, smokeSize.y);
                    FxBit.Spawn(puff, p, sr.sortingLayerID, sr.sortingOrder + 8, litMaterial)
                         .Move(new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(-0.25f, 0.2f)), 0.5f)
                         .Scale(size * 0.7f / pw, size / pw).Tint(new Color(0.62f, 0.58f, 0.6f, smokeAlpha))
                         .Spin(Random.Range(-12f, 12f)).Fade(0.45f).Life(Random.Range(smokeLife.x, smokeLife.y));
                }
            }
            yield return null;
        }
    }

    // Foco del techo: un cono de luz hacia abajo + un circulo en el suelo. Se quedan toda la pelea.
    void EnsureSpotLights(Vector2 home, bool on)
    {
        Transform parent = transform.parent;
        home += spotOffset;
        home.x += visualOffsetX;                                          // centrado en el dibujo del jefe
        Vector2 top = room != null ? new Vector2(home.x, room.CameraPosition.y + room.ViewSize.y * 0.5f - 0.2f) : home + Vector2.up * 4.5f;
        if (ceilingSpot == null)
        {
            spotsAuto = true;
            ceilingSpot = HitFxManager.NewLight(parent, spotColor, Vector2.Distance(top, home) * 1.6f, 0f);
            if (ceilingSpot != null)
            {
                ceilingSpot.name = "Foco del techo";
                ceilingSpot.transform.position = top;
                ceilingSpot.transform.rotation = Quaternion.Euler(0f, 0f, 180f);      // apunta hacia abajo
                ceilingSpot.pointLightOuterAngle = spotAngle;
                ceilingSpot.pointLightInnerAngle = spotAngle * 0.5f;
            }
        }
        if (floorPool == null)
        {
            floorPool = HitFxManager.NewLight(parent, spotColor, poolRadius, 0f);
            if (floorPool != null)
            {
                floorPool.name = "Foco del techo (suelo)";
                floorPool.transform.position = home;
                floorPool.gameObject.AddComponent<ShadowLightSource>();     // sombras que salen desde el centro
            }
        }
        if (on)
        {
            if (ceilingSpot != null) { ceilingSpot.enabled = true; ceilingSpot.intensity = spotIntensity; }
            if (floorPool != null) { floorPool.enabled = true; floorPool.intensity = poolIntensity; }
        }
        else
        {
            if (ceilingSpot != null && ceilingSpot.intensity <= 0f) ceilingSpot.enabled = false;
            if (floorPool != null && floorPool.intensity <= 0f) floorPool.enabled = false;
        }
    }

    IEnumerator SpotOn(float time)
    {
        if (ceilingSpot != null) ceilingSpot.enabled = true;
        if (floorPool != null) floorPool.enabled = true;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / time);
            float flick = Random.value < 0.25f ? Random.Range(0.3f, 1f) : 1f;      // parpadea al encenderse
            if (ceilingSpot != null) ceilingSpot.intensity = spotIntensity * k * flick;
            if (floorPool != null) floorPool.intensity = poolIntensity * k * flick;
            yield return null;
        }
        if (ceilingSpot != null) ceilingSpot.intensity = spotIntensity;
        if (floorPool != null) floorPool.intensity = poolIntensity;
    }

    IEnumerator IntroRoutine(RoomCompleteCinematic cinematic)
    {
        yield return WaitReal(introRoarDelay);

        // Grito: pose de grito, ondas, nubes, piedras y temblor (sin aturdir: es la cinematica)
        StartRoar(false, introRoarShake);
        yield return WaitReal(introHold);
        EndRoar();
        yield return cinematic.EndFocus(true);

        // Ya sin barras negras: aparece la barra de vida y despues empieza la pelea
        yield return ShowBarThenFight();
    }

    /// Reinicio de la sala (entrar de nuevo desde la sala segura): todo desde cero.
    protected override void OnReset()
    {
        mode = Mode.Idle;
        started = false;
        introDone = false;
        vulnerable = false;
        lastAttack = Attack.None;
        nextSummonTime = 0f;
        rageTriggered = pendingRage = false;
        phaseShifting = false;
        damageCarry = 0f;
        eyeChin = -1f;
        breatheWeight = 0f;
        SetRage(false, true);
        roaring = false;
        walkStretch = poseTarget = poseStretch = punch = punchVel = 0f;
        jitter = Vector2.zero;
        stepPhase = 0f;
        if (juice != null) juice.ClearOverlay();
        HideTelegraphs();
        KillMinions(false);
        if (sack != null) sack.HideNow();
        RestoreSprite();
        if (BossHealthBar.Instance != null) BossHealthBar.Instance.Hide();
        if (sr != null) sr.color = Color.white;
        if (juice != null) juice.SnapScale(1f);
        PrepareIntroHidden();
    }

    // ---------- Movimiento ----------
    protected override Vector2 ComputeDesiredVelocity()
    {
        Vector2 toPlayer = PlayerPosition - rb.position;
        // Solo gira hacia el jugador cuando camina o descansa (en un ataque mantiene el lado que eligio)
        if (mode == Mode.Walk || mode == Mode.Idle) FaceDirection(toPlayer);

        walkingNow = mode == Mode.Walk && toPlayer.magnitude > stopDistance;
        if (!walkingNow) return Vector2.zero;

        // Avanza solo mientras da el paso (empuje que sube y baja), y se queda plantado despues de pisar
        float speed = stepPhase < stepMoveFraction ? Mathf.Sin(Mathf.PI * stepPhase / stepMoveFraction) * 1.6f : 0f;
        return Navigate(toPlayer) * moveSpeed * speed * (rageOn ? rageMoveSpeedMultiplier : 1f);
    }

    // ---------- Pasos ----------
    protected override void Tick(float dt)
    {
        if (!walkingNow)
        {
            if (mode == Mode.Walk && stepPhase > 0f) SetPose(null);   // llego cerca del jugador: se planta
            stepPhase = 0f;
            stepLanded = false;
            walkStretch = Mathf.MoveTowards(walkStretch, 0f, dt * 1.5f);
            return;
        }

        float prev = stepPhase;
        stepPhase += dt / Mathf.Max(0.1f, stepTime * Pace * (rageOn ? rageStepTimeMultiplier : 1f));
        if (prev == 0f || stepPhase >= 1f)
        {
            // Empieza un paso: levanta el pie
            stepPhase %= 1f;
            stepLanded = false;
            SetPose(stepSprite);
        }
        if (!stepLanded && stepPhase >= stepMoveFraction)
        {
            // Pisa: aplasta, polvo, temblor minimo y sonido
            stepLanded = true;
            SetPose(stepDoneSprite);
            Vector2 side = Vector2.right * footSpread;
            Vfx.Play(VfxKind.Dust, rb.position + side, Vector2.up, stepDust);
            Vfx.Play(VfxKind.Dust, rb.position - side, Vector2.up, stepDust);
            if (GameFeel.Instance != null && stepShake > 0f) GameFeel.Instance.AddShake(stepShake, Vector2.down);
            Sfx.Play(SfxId.BossStep, rb.position);
        }

        // Squash & stretch lento y marcado: se estira al levantar el pie, se aplasta al pisar y rebota suave
        float sq = rageOn ? rageStepSquashMultiplier : 1f;
        if (stepPhase < stepMoveFraction)
            walkStretch = stepStretch * sq * Mathf.Sin(Mathf.PI * stepPhase / stepMoveFraction);
        else
        {
            float k = (stepPhase - stepMoveFraction) / (1f - stepMoveFraction);
            walkStretch = -stepSquash * sq * Mathf.Exp(-k * 3.5f) * Mathf.Cos(k * 5f);
        }
    }

    // Aplica todo el squash & stretch (pasos + poses + impactos) y el aura
    void LateUpdate()
    {
        if (defeated) return;
        float dt = Time.deltaTime;

        poseStretch = Mathf.Lerp(poseStretch, poseTarget, 1f - Mathf.Exp(-10f * dt));
        punchVel += (-punch * 110f - punchVel * 11f) * dt;      // resorte: rebota y se calma
        punch += punchVel * dt;
        jitter = roaring ? Random.insideUnitCircle * 0.05f : Vector2.zero;

        // Respiracion lenta pero furiosa (inhala despacio, exhala de golpe) cuando esta quieto o aturdido
        bool still = !roaring && (mode == Mode.Idle || mode == Mode.Stunned || (mode == Mode.Walk && !walkingNow) || !introDone);
        breatheWeight = Mathf.MoveTowards(breatheWeight, still ? 1f : 0f, dt * 3f);
        float bTime = Mathf.Max(0.2f, breatheTime * (rageOn ? 0.8f : 1f) / (mode == Mode.Stunned ? 1.25f : 1f));
        breathePhase = (breathePhase + dt / bTime) % 1f;
        float bp = breathePhase;
        float wave = bp < 0.62f ? Mathf.SmoothStep(0f, 1f, bp / 0.62f)
                                : 1f - (1f - Mathf.Pow(1f - (bp - 0.62f) / 0.38f, 3f));
        float bAmount = breatheAmount * (mode == Mode.Stunned ? stunnedBreatheBoost : 1f);
        float breathe = (wave * 2f - 1f) * bAmount * breatheWeight;

        float total = walkStretch + poseStretch + punch + breathe;
        if (juice != null && !(phaseShifting && !roaring))      // en la falsa muerte manda su propio temblor
        {
            if (Mathf.Abs(total) > 0.002f || roaring) juice.SetOverlay(0f, total, jitter);
            else juice.ClearOverlay();
        }
        UpdateAura(dt);
        UpdateEyes(dt);
    }

    /// Golpe de squash (negativo) o stretch (positivo) que rebota y vuelve a la normalidad.
    void Punch(float amount)
    {
        punch = amount;
        punchVel = 0f;
    }

    void SetPose(Sprite s)
    {
        if (sr != null) sr.sprite = s != null ? s : IdleSprite;
    }

    // ---------- Cerebro ----------    // ---------- Cerebro ----------
    IEnumerator Brain()
    {
        while (!introDone) yield return null;               // espera cinematica + fade in de la barra
        yield return WaitActive(introDelay);
        while (!defeated)
        {
            if (pendingRage) { pendingRage = false; yield return RageRoar(); }

            mode = Mode.Walk;
            yield return WaitActive(Random.Range(walkTime.x, walkTime.y) * Pace);
            mode = Mode.Busy;
            SetPose(null);
            if (pendingRage) continue;                       // primero el grito de rabia

            Attack attack = Choose(true);
            yield return Run(attack);
            // Con rabia, despues de invocar puede encadenar otro ataque sin descansar
            if (attack == Attack.Summon && rageOn && !defeated && Random.value < rageComboSummonChance)
            {
                Attack extra = Choose(false);
                yield return Run(extra);
            }
            lastAttack = attack;
            SetPose(null);
            poseTarget = 0f;

            mode = Mode.Idle;
            yield return WaitActive(recoverTime * Pace);
        }
    }

    IEnumerator Run(Attack attack)
    {
        switch (attack)
        {
            case Attack.Melee: yield return MeleeAttack(); break;
            case Attack.Ranged: yield return RangedAttack(); break;
            case Attack.Summon: yield return SummonAttack(); break;
            case Attack.Sack: yield return SackAttack(); break;
        }
        SetPose(null);
    }

    Attack Choose(bool allowSummon)
    {
        float d = Vector2.Distance(PlayerPosition, rb.position);
        int band = d < nearDistance ? 0 : (d < farDistance ? 1 : 2);

        float melee = meleeWeights[band];
        float ranged = projectilePrefab != null ? rangedWeights[band] : 0f;
        float sackW = sack != null ? sackWeights[band] : 0f;
        bool canSummon = allowSummon && summonPool != null && summonPool.Length > 0 && AliveMinions() < maxMinions && Time.time >= nextSummonTime;
        float summon = canSummon ? summonWeights[band] : 0f;

        if (lastAttack == Attack.Melee) melee *= repeatPenalty;
        if (lastAttack == Attack.Ranged) ranged *= repeatPenalty;
        if (lastAttack == Attack.Sack) sackW *= repeatPenalty;
        if (lastAttack == Attack.Summon) summon *= repeatPenalty;

        float total = melee + ranged + sackW + summon;
        if (total <= 0f) return Attack.Melee;

        float r = Random.value * total;
        if ((r -= melee) < 0f) return Attack.Melee;
        if ((r -= ranged) < 0f) return Attack.Ranged;
        if ((r -= sackW) < 0f) return Attack.Sack;
        return Attack.Summon;
    }

    int Repeats(Vector2Int range) => Random.Range(range.x, Mathf.Max(range.x, range.y) + 1) + (Enraged ? enragedExtraRepeats : 0);

    // ---------- Golpe al suelo ----------
    IEnumerator MeleeAttack()
    {
        if (rageOn && Random.value < rageWaveChance) { yield return WaveSlam(); yield break; }
        int hits = Repeats(meleeHits) + (rageOn ? rageExtraSlams : 0);
        for (int i = 0; i < hits && !defeated; i++)
        {
            // El puno cae hacia el lado al que mira (un poco hacia arriba o abajo si el jugador esta ahi)
            Vector2 aim = AimDir();
            float side = Mathf.Abs(aim.x) < 0.05f ? (sr != null && sr.flipX != artFacesLeft ? -1f : 1f) : Mathf.Sign(aim.x);
            Vector2 dir = new Vector2(side, Mathf.Clamp(aim.y, -0.6f, 0.6f)).normalized;
            FaceDirection(dir);
            Vector2 center = rb.position + Vector2.up * slamYOffset + dir * slamReach;
            float charge = (i == 0 ? meleeCharge : meleeComboCharge) * Pace;

            // Carga: levanta el puno y se estira
            SetPose(meleeChargeSprite);
            poseTarget = 0.12f;
            EyeChin();
            Track(Telegraph.Circle(center, slamRadius, charge + 0.05f));
            RaiseWindup();
            ChargeBolts(center, charge);
            yield return WaitActive(charge);

            if (meleeInBetweenSprite != null)
            {
                SetPose(meleeInBetweenSprite);
                poseTarget = 0f;
                yield return WaitActive(inBetweenTime);
            }

            // Impacto: aplasta, grieta, piedras, polvo y temblor
            SetPose(meleeStrikeSprite);
            poseTarget = 0f;
            Punch(-0.3f);
            foreach (var col in Physics2D.OverlapCircleAll(center, slamRadius))
                HazardUtil.TryKillPlayer(col, rb.position, false);
            SpawnCrater(center);
            StartCoroutine(Shockwave(center, slamShockwaveRadius, 0.4f));
            if (slamGlow) SpawnImpactGlow(center);
            SpawnRocks(center, slamRocks, 2f, 5f);
            SlamBolts(center, slamRadius * 1.7f);
            Vfx.Play(VfxKind.Dust, center, Vector2.up, 1.6f);
            Sfx.Play(SfxId.BossSwing, center);
            if (GameFeel.Instance != null) GameFeel.Instance.AddShake(meleeShake, Vector2.down);
            HideTelegraphs();

            yield return WaitActive(slamHold);
            yield return WaitActive(meleeBetween * Pace);
        }
    }

    // ---------- Rabia: golpes en ondas ----------
    // Golpea el suelo una vez por onda; cada onda es un anillo de areas alrededor del jefe, cada vez mas lejos.
    // Las ondas se avisan una tras otra y explotan en secuencia ("pum pum pum pum"). Las areas de una onda
    // se giran respecto a la anterior, asi los huecos cambian y conviene usar el dash para cruzarlas.
    IEnumerator WaveSlam()
    {
        FaceDirection(AimDir());
        EyeChin();
        SetPose(meleeChargeSprite);
        poseTarget = 0.14f;
        RaiseWindup();
        ChargeBolts(rb.position, meleeCharge * Pace * 0.8f);
        yield return WaitActive(meleeCharge * Pace * 0.8f);

        int waves = Random.Range(waveCount.x, Mathf.Max(waveCount.x, waveCount.y) + 1);
        Vector2 center = rb.position;
        float lastImpact = 0f;
        for (int w = 0; w < waves && !defeated; w++)
        {
            float r = waveFirstRadius + w * waveSpacing;
            int count = Mathf.Max(5, Mathf.CeilToInt(2f * Mathf.PI * r / (waveAreaRadius * 2f * waveAreaGap)));
            float offset = (w % 2 == 0 ? 0f : 0.5f) * (360f / count) + Random.Range(-8f, 8f);
            var spots = new List<Vector2>();
            for (int i = 0; i < count; i++)
            {
                float a = (offset + 360f / count * i) * Mathf.Deg2Rad;
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.85f) * r;
                Vector2 inside = ClampToRoom(p, waveAreaRadius * 0.5f);
                if ((inside - p).sqrMagnitude > 0.25f) continue;       // fuera de la sala: no cae
                spots.Add(p);
                Track(Telegraph.Circle(p, waveAreaRadius, waveTelegraph));
            }
            StartCoroutine(WaveImpact(center, spots, r, w, waveTelegraph, w == waves - 1));
            lastImpact = waveTelegraph;
            yield return WaitActive(waveInterval);
            lastImpact -= waveInterval;
        }
        if (lastImpact > 0f) yield return WaitActive(lastImpact);
        yield return WaitActive(slamHold);
        SetPose(null);
    }

    IEnumerator WaveImpact(Vector2 center, List<Vector2> spots, float radius, int wave, float delay, bool last)
    {
        yield return WaitActive(delay);
        if (defeated) yield break;

        // El jefe golpea el suelo en cada onda
        SetPose(meleeStrikeSprite);
        poseTarget = 0f;
        Punch(-0.25f);
        if (wave == 0) { SpawnCrater(center); if (slamGlow) SpawnImpactGlow(center); }

        foreach (var p in spots)
        {
            foreach (var col in Physics2D.OverlapCircleAll(p, waveAreaRadius))
                HazardUtil.TryKillPlayer(col, p, false);
            Vfx.Play(VfxKind.Dust, p, Vector2.up, 1.1f);
            SpawnRocks(p, 2, 1.5f, 3f);
        }
        StartCoroutine(StrikeSpots(spots));
        LightingDirector.Pulse(0.6f, 0.12f, 0.25f);
        StartCoroutine(Shockwave(center + Vector2.up * 0.2f, radius + waveAreaRadius, 0.35f));
        Sfx.Play(SfxId.BossSwing, center, 0.9f, 0.9f + wave * 0.08f);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(meleeShake * 0.6f, Vector2.down);

        yield return WaitActive(0.12f);
        if (!defeated && !last) SetPose(meleeChargeSprite);      // vuelve a levantar el puno para el siguiente
    }

    // ---------- Proyectiles en 360 grados ----------
    IEnumerator RangedAttack()
    {
        // Con rabia: a veces rafaga apuntada (uno tras otro); si no, los de 360 grados mas rapido
        if (rageOn && Random.value < rageAimedChance) { yield return AimedBarrage(); yield break; }
        float chargeMul = rageOn ? rageRangedChargeMultiplier : 1f;
        int count = Repeats(volleys);
        float step = 360f / rays;
        Vector2 toPlayer = AimDir();
        FaceDirection(toPlayer);
        float offset = firstVolleyAimsAtPlayer ? Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg : Random.Range(0f, step);

        for (int v = 0; v < count && !defeated; v++)
        {
            // Cada rafaga gira las lineas: los huecos seguros de la anterior ya no lo son
            if (v > 0) offset += step * Random.Range(0.35f, 0.65f);

            Vector2 origin = Mirrored(muzzle, rb.position);
            var dirs = new Vector2[rays];
            float charge = rangedCharge * Pace * chargeMul;
            for (int i = 0; i < rays; i++)
            {
                float a = (offset + step * i) * Mathf.Deg2Rad;
                dirs[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Track(Telegraph.Rect(origin, dirs[i], rangedTelegraphLength, rangedTelegraphWidth, charge));
            }

            // Carga: se encoge
            SetPose(rangedChargeSprite);
            poseTarget = -0.12f;
            EyeChin();
            yield return WaitActive(charge);

            if (rangedInBetweenSprite != null)
            {
                SetPose(rangedInBetweenSprite);
                poseTarget = 0f;
                yield return WaitActive(inBetweenTime);
            }

            // Disparo: se abre de golpe
            SetPose(rangedReleaseSprite);
            poseTarget = 0f;
            Punch(0.28f);
            foreach (var dir in dirs)
            {
                EnemyProjectile p = Instantiate(projectilePrefab, origin + dir * 0.6f, Quaternion.identity,
                                                room != null ? room.transform : null);
                IgnoreSelf(p.gameObject);
                p.Launch(dir, Speed);
                ForceVelocity(p, dir, Speed);
                Track(p.gameObject);
            }
            Vfx.Play(VfxKind.Dust, origin, Vector2.up, 1.2f);
            Sfx.Play(SfxId.BossVolley, origin);
            if (GameFeel.Instance != null) GameFeel.Instance.AddShake(0.3f);

            yield return WaitActive(rangedBetween * Pace);
        }
    }

    // Rafaga apuntada: carga y lanza un proyectil hacia el jugador, uno tras otro (alterna las dos poses)
    IEnumerator AimedBarrage()
    {
        int shots = Random.Range(aimedShots.x, Mathf.Max(aimedShots.x, aimedShots.y) + 1);
        EyeChin();
        for (int i = 0; i < shots && !defeated; i++)
        {
            Vector2 origin = Mirrored(muzzle, rb.position);
            Vector2 aim = ((Vector2)PlayerPosition - origin);
            aim = aim.sqrMagnitude > 0.001f ? aim.normalized : Vector2.down;
            FaceDirection(aim);
            float a = (Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + Random.Range(-aimedSpread, aimedSpread)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

            SetPose(rangedChargeSprite);
            poseTarget = -0.08f;
            Track(Telegraph.Rect(origin, dir, rangedTelegraphLength, rangedTelegraphWidth, aimedCharge));
            yield return WaitActive(aimedCharge);

            SetPose(rangedReleaseSprite);
            poseTarget = 0f;
            Punch(0.2f);
            EnemyProjectile p = Instantiate(projectilePrefab, origin + dir * 0.6f, Quaternion.identity,
                                            room != null ? room.transform : null);
            IgnoreSelf(p.gameObject);
            p.Launch(dir, Speed * 1.1f);
            ForceVelocity(p, dir, Speed * 1.1f);
            Track(p.gameObject);
            Sfx.Play(SfxId.BossVolley, origin, 0.8f, Random.Range(1.05f, 1.2f));
            if (GameFeel.Instance != null) GameFeel.Instance.AddShake(0.15f);
            yield return WaitActive(aimedRelease);
        }
    }

    // ---------- Invocacion ----------
    IEnumerator SummonAttack()
    {
        // El mismo grito de la entrada y de la rabia
        FaceDirection(AimDir());
        EyeChin();
        StartRoar(true, roarShake);
        yield return WaitActive(roarTime * 0.5f);

        int count = Mathf.Min(Random.Range(summonCount.x, Mathf.Max(summonCount.x, summonCount.y) + 1), maxMinions - AliveMinions());
        var spots = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            Vector2 p = FindSummonSpot();
            spots.Add(p);
            Track(Telegraph.Circle(p, 0.7f, summonTelegraph));
        }
        yield return WaitActive(summonTelegraph);

        foreach (var p in spots)
        {
            Enemy prefab = summonPool[Random.Range(0, summonPool.Length)];
            if (prefab == null) continue;
            Enemy e = Instantiate(prefab, p, Quaternion.identity, room != null ? room.transform : null);
            minions.Add(e);
            Vfx.Play(VfxKind.SpawnPoof, p + Vector2.up * 0.4f, Vector2.up, summonPoofScale);
            Sfx.Play(SfxId.EnemySpawn, p);
        }
        nextSummonTime = Time.time + summonCooldown;

        yield return WaitActive(Mathf.Max(0.2f, roarTime * 0.5f - summonTelegraph));
        EndRoar();
    }

    Vector2 FindSummonSpot()
    {
        Vector2 center = room != null ? (Vector2)room.CameraPosition : rb.position;
        Vector2 half = room != null ? room.ViewSize * 0.5f - new Vector2(1.5f, 1.2f) : new Vector2(6f, 3f);
        Vector2 best = rb.position + Random.insideUnitCircle.normalized * summonRadius.x;

        for (int i = 0; i < 30; i++)
        {
            Vector2 p = rb.position + Random.insideUnitCircle.normalized * Random.Range(summonRadius.x, summonRadius.y);
            if (Mathf.Abs(p.x - center.x) > half.x || Mathf.Abs(p.y - center.y) > half.y) continue;
            if (Vector2.Distance(p, PlayerPosition) < summonMinDistanceFromPlayer) continue;
            if (obstacleMask.value != 0 && Physics2D.OverlapCircle(p, 0.5f, obstacleMask) != null) continue;
            return p;
        }
        return best;
    }

    // ---------- Saco ----------
    IEnumerator SackAttack()
    {
        if (sack == null) yield break;
        // Con rabia puede fingir que quedo vendido y lanzarlo otra vez (hasta 2 seguidos)
        bool canRepeat = rageOn && Random.value < rageSackRepeatChance;
        yield return SackThrow(canRepeat);
        SetPose(null);
    }

    IEnumerator SackThrow(bool canRepeat)
    {
        Vector2 target = ClampToRoom(PlayerPosition, 1.2f);
        float windup = sackWindup * Pace * (canRepeat || !rageOn ? 1f : 0.8f);
        FaceDirection(target - rb.position);
        SetPose(sackChargeSprite);
        poseTarget = 0.1f;
        EyeChin();
        TelegraphHandle circle = Track(Telegraph.Circle(target, sackRadius, windup + sackFlightTime));
        yield return WaitActive(windup);

        // Lanza: pose sin saco en la espalda hasta que el saco vuelva
        SetPose(sackThrowSprite);
        poseTarget = 0f;
        Punch(0.25f);
        Vector2 from = Mirrored(sackHand, rb.position + Vector2.up * 0.8f);
        yield return sack.Fly(from, target, sackFlightTime);
        if (circle != null) circle.Hide();
        sack.Land(sackLandShake);

        PlayerHealth ph = Player;
        bool inside = ph != null && !ph.IsDead && !ph.IsInvulnerable && GameIsPlaying
                      && Vector2.Distance(ph.transform.position, target) <= sackRadius;

        if (inside)
        {
            // Atrapado: el jugador mashea para salir. El jefe espera.
            yield return sack.Capture(ph.Controller, rb.position, null);
            yield return WaitActive(0.3f);
            yield return sack.ReturnTo(transform, sackReturnTime);
            yield break;
        }

        // Fallo: queda "vendido" (quieto, respirando furioso). Si va a repetir, es un vendido falso y corto.
        mode = Mode.Stunned;
        vulnerable = true;
        Sfx.Play(SfxId.BossStun, rb.position);
        SetPose(stunnedSprite != null ? stunnedSprite : sackThrowSprite);
        float left = canRepeat ? Random.Range(fakeStunTime.x, fakeStunTime.y) : stunTime;
        float nextStars = 0f;
        while (left > 0f && !defeated)
        {
            if (GameIsPlaying && Time.time >= nextStars)
            {
                nextStars = Time.time + 0.9f;
                Vfx.Play(VfxKind.Stars, HeadPos + Vector2.up * 0.3f, Vector2.up, 0.6f);
            }
            float chunk = Mathf.Min(0.1f, left);
            yield return WaitActive(chunk);
            left -= chunk;
        }
        vulnerable = false;
        SetPose(sackThrowSprite);
        mode = Mode.Busy;
        yield return sack.ReturnTo(transform, sackReturnTime * (canRepeat ? 0.6f : 1f));

        if (canRepeat && !defeated)
        {
            Punch(-0.15f);                                   // se recupera de golpe
            yield return SackThrow(false);
        }
    }

    // Punto de un hijo (boca, mano) del lado al que MIRA el jefe: el sprite se voltea con flipX y el hijo no,
    // asi que si mira al otro lado se refleja su posicion.
    Vector2 Mirrored(Transform point, Vector2 fallback)
    {
        if (point == null) return fallback;
        Vector2 off = (Vector2)point.position - (Vector2)transform.position;
        bool flipped = sr != null && sr.flipX;
        if (flipped) off.x = -off.x;
        return (Vector2)transform.position + off;
    }

    // Velocidad siempre positiva (un valor negativo en el Inspector mandaba los proyectiles hacia atras)
    float Speed => Mathf.Abs(projectileSpeed);

    [Tooltip("Escribe en la Console origen, destino y velocidad real de los proyectiles apuntados (para revisar).")]
    [SerializeField] bool debugProjectiles = false;

    // Asegura la direccion del proyectil (por si el prefab tiene otro script o un ajuste que la invierta)
    // y dibuja en la vista Scene la linea por donde deberia ir (roja, 1 segundo).
    void ForceVelocity(EnemyProjectile p, Vector2 dir, float speed)
    {
        var prb = p.GetComponent<Rigidbody2D>();
        if (prb != null)
        {
            prb.bodyType = RigidbodyType2D.Kinematic;
            prb.linearVelocity = dir.normalized * speed;
        }
        Debug.DrawRay(p.transform.position, dir.normalized * 3f, Color.red, 1f);
        if (debugProjectiles) StartCoroutine(LogProjectile(p, dir));
    }

    IEnumerator LogProjectile(EnemyProjectile p, Vector2 dir)
    {
        Vector2 start = p.transform.position;
        Vector2 player = PlayerPosition;
        yield return new WaitForSeconds(0.15f);
        if (p == null) { Debug.Log("[Jefe] El proyectil se destruyo antes de 0,15 s (choco con algo al salir)."); yield break; }
        Vector2 moved = (Vector2)p.transform.position - start;
        var prb = p.GetComponent<Rigidbody2D>();
        Debug.Log("[Jefe] salida " + start + " | jugador " + player + " | direccion pedida " + dir +
                  " | se movio " + moved + " | velocidad " + (prb != null ? prb.linearVelocity.ToString() : "sin Rigidbody2D") +
                  " | Projectile Speed del Inspector " + projectileSpeed, p);
    }

    // Los proyectiles no chocan con el cuerpo del jefe (si no, rebotan hacia atras)
    void IgnoreSelf(GameObject projectile)
    {
        var mine = GetComponentsInChildren<Collider2D>();
        foreach (var pc in projectile.GetComponentsInChildren<Collider2D>())
            foreach (var bc in mine)
                if (pc != null && bc != null) Physics2D.IgnoreCollision(pc, bc, true);
    }

    // ---------- Grito ----------
    /// Pose de grito + ondas expansivas, nubes en 8 direcciones, piedras y temblor. 'stun' = aturde al jugador.
    void StartRoar(bool stun, float shake)
    {
        roaring = true;
        SetPose(roarSprite);
        poseTarget = 0.14f;
        Punch(0.22f);
        Sfx.Play(SfxId.BossRoar, rb.position);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(shake);
        LightingDirector.FlashGlobal(roarGlobalFlash, 0.7f);
        LightingDirector.Pulse(0.8f, 0.15f, 0.5f);

        Vector2 c = rb.position;
        StartCoroutine(Shockwaves(c + Vector2.up * 0.3f));
        SpawnClouds(c);
        SpawnRocks(c, roarRocks, 3f, 6f);
        SpawnDebris(roarDebris);
        if (stun) StunPlayer();
    }

    void EndRoar()
    {
        roaring = false;
        poseTarget = 0f;
        SetPose(null);
    }

    // Grito de rabia: aparece el aura roja y el humo de la cabeza (una sola vez por pelea)
    IEnumerator RageRoar()
    {
        mode = Mode.Busy;
        FaceDirection(AimDir());
        StartRoar(true, Mathf.Min(1f, roarShake * 1.3f));
        SetRage(true, false);
        Vfx.Play(VfxKind.Explosion, FocusPoint, Vector2.zero, 1.2f);
        yield return WaitActive(roarTime * 1.3f);
        EndRoar();
    }

    void StunPlayer()
    {
        PlayerHealth ph = Player;
        if (ph == null || ph.IsDead || ph.IsInvulnerable || !GameIsPlaying || ph.Controller == null) return;
        Vector2 away = (Vector2)ph.transform.position - rb.position;
        if (roarStunRadius > 0f && away.magnitude > roarStunRadius) return;
        if (roarStunTime > 0f) ph.Controller.Stun(roarStunTime);
        if (roarPush > 0f) ph.Controller.ApplyKnockback(away.sqrMagnitude > 0.001f ? away.normalized : Vector2.down, roarPush);
    }

    // ---------- Rabia: llamas (ki) que brotan del cuerpo ----------
    void BuildAura()
    {
        if (sr == null) return;
        auraGlow = MakeAuraPart("Rage Glow", ItemVisuals.Glow, sr.sortingOrder - 3, rageAuraSize);
        if (groundRing)
            auraRing = MakeAuraPart("Rage Ring", BossFxSprites.Ring, sr.sortingOrder + groundOrderOffset + 1, groundRingSize);

        // Aura dibujada por ti: hija del sprite del jefe, en su mismo lugar y escala (mismo lienzo y pivot)
        if (auraBackFrames != null && auraBackFrames.Length > 0)
        {
            auraBack = MakeFramePart("Rage Aura Back", sr.sortingOrder - 1);
            if (auraLayerGlow) auraBackGlow = MakeGlowCopy(auraBack, sr.sortingOrder - 2);
        }
        if (auraFrontFrames != null && auraFrontFrames.Length > 0)
        {
            auraFront = MakeFramePart("Rage Aura Front", sr.sortingOrder + 2);
            if (auraLayerGlow) auraFrontGlow = MakeGlowCopy(auraFront, sr.sortingOrder + 1);
        }
        SetRage(false, true);
    }

    SpriteRenderer MakeAuraPart(string label, Sprite sprite, int order, float size)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = ItemVisuals.Unlit;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = order;
        SetWorldSize(go.transform, sprite, size);
        return r;
    }

    // Copia del aura un poco mas grande, de un solo color calido y muy transparente: hace de brillo
    SpriteRenderer MakeGlowCopy(SpriteRenderer layer, int order)
    {
        var go = new GameObject(layer.name + " Glow");
        go.transform.SetParent(layer.transform, false);
        go.transform.localScale = Vector3.one * auraGlowScale;
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = auraGlowMaterial != null ? auraGlowMaterial : ItemVisuals.Unlit;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = order;
        r.enabled = false;
        return r;
    }

    SpriteRenderer MakeFramePart(string label, int order)
    {
        var go = new GameObject(label);
        go.transform.SetParent(sr.transform, false);
        go.transform.localPosition = auraFrameOffset;
        go.transform.localScale = Vector3.one * auraFrameScale;
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = auraMaterial != null ? auraMaterial : ItemVisuals.Unlit;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = order;
        r.enabled = false;
        return r;
    }

    void SetWorldSize(Transform t, Sprite sprite, float size)
    {
        Vector3 ls = t.parent != null ? t.parent.lossyScale : Vector3.one;
        float k = size / Mathf.Max(0.01f, sprite.bounds.size.x);
        t.localScale = new Vector3(k / Mathf.Max(0.01f, Mathf.Abs(ls.x)), k / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
    }

    void SetRage(bool on, bool instant)
    {
        rageOn = on;
        if (instant) auraAlpha = on ? 1f : 0f;
        if (sr != null) sr.color = on ? enragedTint : Color.white;
        if (juice != null)
        {
            if (instant) juice.SnapScale(on ? rageScale : 1f);
            else juice.SetScaleMultiplier(on ? rageScale : 1f, 2.5f);           // crece de a poco durante el grito
        }
        if (headSmoke != null) { StopCoroutine(headSmoke); headSmoke = null; }
        if (on && isActiveAndEnabled) headSmoke = StartCoroutine(HeadSmokeLoop());
        if (!on && instant)
        {
            if (auraGlow != null) auraGlow.enabled = false;
            if (auraRing != null) auraRing.enabled = false;
            if (auraBack != null) auraBack.enabled = false;
            if (auraFront != null) auraFront.enabled = false;
            if (auraBackGlow != null) auraBackGlow.enabled = false;
            if (auraFrontGlow != null) auraFrontGlow.enabled = false;
        }
    }

    void UpdateAura(float dt)
    {
        if (auraGlow == null || sr == null) return;
        // Brasas: todo el tiempo con rabia (aunque el aura este apagada)
        if (auraEmbers && rageOn && GameIsPlaying) SpawnEmbers(dt);

        bool auraOn = rageOn && (!auraOnlyWhileRoaring || roaring);
        float speed = auraOn ? 4f : 1f / Mathf.Max(0.05f, auraFadeOut);
        auraAlpha = Mathf.MoveTowards(auraAlpha, auraOn ? 1f : 0f, dt * speed);
        bool show = auraAlpha > 0.001f;
        auraGlow.enabled = show;
        if (auraRing != null) auraRing.enabled = show;
        if (auraBack != null) auraBack.enabled = show;
        if (auraFront != null) auraFront.enabled = show;
        if (auraBackGlow != null) auraBackGlow.enabled = show;
        if (auraFrontGlow != null) auraFrontGlow.enabled = show;
        if (!show) return;

        // Tu aura en cuadros: misma pose y lado que el jefe
        auraFrameTime += dt;
        // (posicion y tamano se pueden ajustar en Play para encajar el aura)
        if (auraBack != null)
        {
            auraBack.transform.localPosition = auraFrameOffset;
            auraBack.transform.localScale = Vector3.one * auraFrameScale;
            PlayFrames(auraBack, auraBackFrames, auraAlpha * auraBackAlpha);
            SyncGlow(auraBackGlow, auraBack, auraAlpha * auraBackAlpha);
        }
        if (auraFront != null)
        {
            auraFront.transform.localPosition = auraFrameOffset;
            auraFront.transform.localScale = Vector3.one * auraFrameScale;
            PlayFrames(auraFront, auraFrontFrames, auraAlpha * auraFrontAlpha);
            SyncGlow(auraFrontGlow, auraFront, auraAlpha * auraFrontAlpha);
        }

        // Anillo de energia en el piso, que late
        if (auraRing != null)
        {
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            auraRing.transform.position = new Vector3(rb.position.x, rb.position.y + 0.05f, transform.position.z);
            Vector3 ls = transform.lossyScale;
            float k = groundRingSize * (0.92f + 0.08f * beat) / Mathf.Max(0.01f, BossFxSprites.Ring.bounds.size.x);
            auraRing.transform.localScale = new Vector3(k / Mathf.Max(0.01f, Mathf.Abs(ls.x)), k * 0.38f / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
            auraRing.color = new Color(groundRingColor.r, groundRingColor.g, groundRingColor.b, groundRingColor.a * (0.6f + 0.4f * beat) * auraAlpha);
        }

        Bounds bb = sr.bounds;
        auraGlow.transform.position = new Vector3(bb.center.x, bb.center.y, transform.position.z);
        float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 6f, 0.3f);
        auraGlow.color = new Color(rageColor.r * 0.7f, rageColor.g * 0.5f, rageColor.b * 0.5f, 0.28f * auraAlpha * flicker);

        // Llamas: brotan del contorno del cuerpo y suben, de amarillo a rojo oscuro
        if (!rageOn || !GameIsPlaying || !flameParticles || auraAlpha < 0.5f) return;
        flameAccum += flameRate * dt;
        Material flameMat = auraMaterial != null ? auraMaterial : ItemVisuals.Unlit;
        while (flameAccum >= 1f)
        {
            flameAccum -= 1f;
            Sprite flame = flameSprites != null && flameSprites.Length > 0 ? flameSprites[Random.Range(0, flameSprites.Length)] : BossFxSprites.Flame;
            if (flame == null) continue;
            float fw = Mathf.Max(0.01f, flame.bounds.size.x);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector2 p = (Vector2)bb.center + new Vector2(Mathf.Cos(ang) * bb.extents.x * 0.7f, Mathf.Sin(ang) * bb.extents.y * 0.75f);
            bool front = Random.value < flameFront;
            float size = flameSize * Random.Range(0.7f, 1.3f);
            FxBit.Spawn(flame, p, sr.sortingLayerID, sr.sortingOrder + (front ? 1 : -2), flameMat)
                 .Move(new Vector2(Random.Range(-0.3f, 0.3f), flameSpeed * Random.Range(0.8f, 1.2f)), 0.5f)
                 .Scale(size / fw, size * 0.25f / fw)
                 .Tint(front ? new Color(flameStart.r, flameStart.g, flameStart.b, flameStart.a * 0.55f) : flameStart)
                 .ColorTo(flameMid, flameEnd)
                 .Life(Random.Range(0.35f, 0.6f));
        }
    }

    void SyncGlow(SpriteRenderer glow, SpriteRenderer layer, float alpha)
    {
        if (glow == null) return;
        glow.sprite = layer.sprite;
        glow.flipX = layer.flipX;
        glow.transform.localScale = Vector3.one * auraGlowScale;
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 4f);
        glow.color = new Color(auraGlowColor.r, auraGlowColor.g, auraGlowColor.b, auraGlowAlpha * alpha * pulse);
    }

    // Brasas: un punto brillante con su halo, suben desde los pies balanceandose y se desvanecen
    void SpawnEmbers(float dt)
    {
        emberAccum += emberRate * dt;
        Sprite dot = ItemVisuals.Dot, halo = ItemVisuals.Glow;
        float dw = Mathf.Max(0.01f, dot.bounds.size.x), hw = Mathf.Max(0.01f, halo.bounds.size.x);
        float scale = juice != null ? Mathf.Max(1f, rageScale) : 1f;
        while (emberAccum >= 1f)
        {
            emberAccum -= 1f;
            Vector2 p = rb.position + new Vector2(Random.Range(-0.5f, 0.5f) * emberAreaWidth * scale, Random.Range(-0.1f, 0.35f));
            Vector2 v = new Vector2(Random.Range(-0.25f, 0.25f), Random.Range(emberRiseSpeed.x, emberRiseSpeed.y));
            float life = Random.Range(emberLife.x, emberLife.y);
            int order = sr.sortingOrder + (Random.value < 0.4f ? 3 : -2);
            float k = Random.Range(0.7f, 1.3f);
            FxBit.Spawn(halo, p, sr.sortingLayerID, order, auraGlowMaterial != null ? auraGlowMaterial : ItemVisuals.Unlit)
                 .Move(v, 0.2f).Scale(emberGlowSize * k / hw, emberGlowSize * k * 0.4f / hw)
                 .Tint(emberGlowColor).Fade(0.2f).Life(life);
            FxBit.Spawn(dot, p, sr.sortingLayerID, order + 1, ItemVisuals.Unlit)
                 .Move(v, 0.2f).Scale(emberSize * k / dw, emberSize * k * 0.3f / dw)
                 .Tint(emberColor).Fade(0.2f).Life(life);
        }
    }

    void PlayFrames(SpriteRenderer r, Sprite[] frames, float alpha)
    {
        int i = Mathf.FloorToInt(auraFrameTime * Mathf.Max(1f, auraFps)) % frames.Length;
        r.sprite = frames[i];
        r.flipX = sr.flipX;
        r.color = new Color(1f, 1f, 1f, alpha);
    }

    IEnumerator HeadSmokeLoop()
    {
        while (rageOn && !defeated)
        {
            if (GameIsPlaying && rageHeadSmoke)
            {
                Vector2 p = HeadPos + new Vector2(Random.Range(-0.25f, 0.25f), 0f);
                FxBit.Spawn(cloudSprite != null ? cloudSprite : BossFxSprites.Puff, p, sr.sortingLayerID, sr.sortingOrder + 1, ItemVisuals.Unlit)
                     .Move(new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.8f, 1.3f)), 0.6f)
                     .Scale(0.35f, 1.1f).Tint(headSmokeColor).Life(Random.Range(1.1f, 1.5f));
            }
            yield return new WaitForSeconds(headSmokeEvery);
        }
        headSmoke = null;
    }

    Vector2 HeadPos
    {
        get
        {
            if (head != null) return head.position;
            if (sr == null) return rb.position + Vector2.up * 1.5f;
            Bounds b = sr.bounds;
            Vector2 e = FallbackEyes(b);
            return new Vector2(e.x, e.y + b.size.y * 0.08f);
        }
    }

    // ---------- Efectos ----------
    IEnumerator Shockwaves(Vector2 center)
    {
        for (int i = 0; i < shockwaves; i++)
        {
            StartCoroutine(Shockwave(center, shockwaveRadius, shockwaveTime));
            yield return new WaitForSeconds(0.14f);
        }
    }

    IEnumerator Shockwave(Vector2 center, float radius, float time)
    {
        Sprite ring = shockwaveSprite != null ? shockwaveSprite : BossFxSprites.Ring;
        float ringWidth = Mathf.Max(0.01f, ring.bounds.size.x);
        FxBit.Spawn(ring, center, sr.sortingLayerID, sr.sortingOrder + groundOrderOffset + 1, ItemVisuals.Unlit)
             .Scale(0.5f / ringWidth, radius * 2f / ringWidth, true)
             .Tint(shockwaveColor).Fade(0.25f).Life(time);
        yield break;
    }

    // Brillo naranja en el centro del golpe y chispas que suben (como brasas)
    void SpawnImpactGlow(Vector2 center)
    {
        Sprite glow = ItemVisuals.Glow;
        float gw = Mathf.Max(0.01f, glow.bounds.size.x);
        FxBit.Spawn(glow, center, sr.sortingLayerID, sr.sortingOrder + groundOrderOffset + 2, ItemVisuals.Unlit)
             .Scale(1.2f / gw, 3.2f / gw, true).Tint(slamGlowColor).Fade(0.1f).Life(0.45f);
        Sprite dot = ItemVisuals.Dot;
        float dw = Mathf.Max(0.01f, dot.bounds.size.x);
        for (int i = 0; i < slamEmbers; i++)
        {
            Vector2 p = center + Random.insideUnitCircle * 0.6f;
            float size = Random.Range(0.06f, 0.12f) / dw;
            FxBit.Spawn(dot, p, sr.sortingLayerID, sr.sortingOrder + 2, ItemVisuals.Unlit)
                 .Move(new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(1.5f, 3.5f)), 1.2f)
                 .Scale(size, size * 0.4f).Tint(new Color(1f, 0.75f, 0.3f, 1f))
                 .ColorTo(new Color(1f, 0.45f, 0.1f, 1f), new Color(0.8f, 0.2f, 0.05f, 0f))
                 .Life(Random.Range(0.6f, 1.1f));
        }
    }

    // Nubes disparadas en direcciones radiales (8 = cada 45 grados), no muy grandes
    void SpawnClouds(Vector2 center)
    {
        if (roarClouds <= 0) return;
        Sprite puff = cloudSprite != null ? cloudSprite : BossFxSprites.Puff;
        float w = Mathf.Max(0.01f, puff.bounds.size.x);
        float offset = Random.Range(0f, 360f / roarClouds);
        for (int i = 0; i < roarClouds; i++)
        {
            float a = (offset + 360f / roarClouds * i) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.75f);
            FxBit.Spawn(puff, center + d * 0.6f, sr.sortingLayerID, sr.sortingOrder + 2, ItemVisuals.Unlit)
                 .Move(d * cloudSpeed * Random.Range(0.85f, 1.15f), 3f)
                 .Scale(cloudSize * 0.5f / w, cloudSize * 1.3f / w)
                 .Tint(cloudColor).Fade(0.3f).Life(Random.Range(0.6f, 0.8f));
        }
    }

    // Piedras que saltan en parabola, rebotan y se desvanecen
    void SpawnRocks(Vector2 center, int count, float minSpeed, float maxSpeed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            d.y *= 0.75f;
            SpawnRock(center + d * 0.3f, d * Random.Range(minSpeed, maxSpeed), 0.1f, Random.Range(4f, 7.5f), sr.sortingOrder + 1);
        }
    }

    // Piedritas que caen del techo por la sala
    void SpawnDebris(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 ground = ClampToRoom(rb.position + Random.insideUnitCircle * 7f, 1f);
            SpawnRock(ground, Random.insideUnitCircle * 0.4f, Random.Range(5f, 8f), 0f, sr.sortingOrder + 3,
                      Random.Range(0f, 0.35f));
        }
    }

    void SpawnRock(Vector2 ground, Vector2 vel, float height, float up, int order, float delay = 0f, float sizeMul = 1f)
    {
        Sprite[] set = rockSprites != null && rockSprites.Length > 0 ? rockSprites : BossFxSprites.Rocks;
        Sprite rock = set[Random.Range(0, set.Length)];
        if (rock == null) return;
        float w = Mathf.Max(0.01f, rock.bounds.size.x);
        float size = Random.Range(0.22f, 0.42f) * sizeMul / w;
        var b = FxBit.Spawn(rock, ground, sr.sortingLayerID, order, litMaterial)
                     .Move(vel, 1.5f).Arc(height, up, 28f, 1).Spin(Random.Range(-540f, 540f))
                     .Scale(size, size).Fade(0.75f).Life(Random.Range(1.3f, 1.8f));
        if (delay > 0f) StartCoroutine(Delayed(b.gameObject, delay));
    }

    static IEnumerator Delayed(GameObject go, float delay)
    {
        go.SetActive(false);
        yield return new WaitForSeconds(delay);
        if (go != null) go.SetActive(true);
    }

    // Crater en el suelo (piedras en circulo, centro hundido y grietas) que se queda y se desvanece poco a poco
    void SpawnCrater(Vector2 center)
    {
        Sprite crater = crackSprite != null ? crackSprite : BossFxSprites.Crater;
        float w = Mathf.Max(0.01f, crater.bounds.size.x);
        float size = craterSize / w;
        float life = crackHold + crackFade;
        FxBit.Spawn(crater, center, sr.sortingLayerID, sr.sortingOrder + groundOrderOffset, litMaterial)
             .Scale(size, size).Pop(0.15f).Flip(Random.value < 0.5f)
             .Fade(crackHold / Mathf.Max(0.01f, life)).Life(life);
    }

    // ---------- Ojos: brillo rojo y destello ("chin") antes de cada ataque ----------
    void BuildEyes()
    {
        if (sr == null) return;
        eyeGlow = MakeEyePart("Eye Glow", ItemVisuals.Glow, eyeGlowSize);
        eyeCore = MakeEyePart("Eye Core", ItemVisuals.Glow, eyeGlowSize * 0.35f);
        eyeFlare = MakeEyePart("Eye Flare", BossFxSprites.Star, eyeFlashSize);
        eyeGlow.enabled = eyeCore.enabled = eyeFlare.enabled = false;
    }

    SpriteRenderer MakeEyePart(string label, Sprite sprite, float size)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = ItemVisuals.Unlit;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + 3;
        SetWorldSize(go.transform, sprite, size);
        return r;
    }

    /// Destello rapido en los ojos: avisa que va a atacar.
    void EyeChin() => eyeChin = 0f;

    void UpdateEyes(float dt)
    {
        if (eyeGlow == null) return;
        float glow = rageOn ? (0.55f + 0.2f * Mathf.Sin(Time.time * 7f)) : 0f;
        float chin = 0f;
        if (eyeChin >= 0f)
        {
            eyeChin += dt;
            chin = eyeChin < 0.05f ? eyeChin / 0.05f : 1f - (eyeChin - 0.05f) / 0.22f;
            if (chin <= 0f) { chin = 0f; eyeChin = -1f; }
        }
        float total = Mathf.Max(glow, chin);
        bool show = total > 0.01f;
        eyeGlow.enabled = eyeCore.enabled = show;
        eyeFlare.enabled = chin > 0.01f;
        if (!show) return;

        Vector3 pos = EyePos;
        eyeGlow.transform.position = eyeCore.transform.position = eyeFlare.transform.position = pos;
        eyeGlow.color = new Color(eyeColor.r, eyeColor.g, eyeColor.b, total * 0.85f);
        eyeCore.color = new Color(1f, 0.85f, 0.8f, total);
        if (eyeFlare.enabled)
        {
            eyeFlare.color = new Color(1f, Mathf.Lerp(0.3f, 0.9f, chin), Mathf.Lerp(0.25f, 0.85f, chin), chin);
            SetWorldSize(eyeFlare.transform, eyeFlare.sprite, eyeFlashSize * (0.6f + 0.4f * chin));
            eyeFlare.transform.rotation = Quaternion.Euler(0f, 0f, eyeChin * 120f);
        }
    }

    Vector3 EyePos
    {
        get
        {
            if (eyes != null) return eyes.position;
            Vector2? local = sr != null ? EyeLocal(sr.sprite) : null;
            if (!local.HasValue) return FallbackEyes(sr.bounds);
            Vector2 l = local.Value;
            if (sr.flipX) l.x = -l.x;
            return sr.transform.TransformPoint(l);
        }
    }

    Vector2 FallbackEyes(Bounds b)
    {
        float fx = sr != null && sr.flipX ? 1f - eyeFallback.x : eyeFallback.x;
        return new Vector2(b.min.x + fx * b.size.x, b.min.y + eyeFallback.y * b.size.y);
    }

    // Busca los ojos en el dibujo: el centro de los pixeles rojo intenso (una vez por pose)
    Vector2? EyeLocal(Sprite s)
    {
        if (s == null) return null;
        if (eyeCache.TryGetValue(s, out var cached)) return cached;
        Vector2? result = null;
        try
        {
            Texture2D tex = s.texture;
            Rect r = s.textureRect;
            int x0 = Mathf.FloorToInt(r.x), y0 = Mathf.FloorToInt(r.y), w = Mathf.FloorToInt(r.width), h = Mathf.FloorToInt(r.height);
            Color32[] px = tex.GetPixels32();
            int texW = tex.width;
            double sx = 0, sy = 0; int n = 0;
            for (int y = 0; y < h; y += 2)
                for (int x = 0; x < w; x += 2)
                {
                    Color32 c = px[(y0 + y) * texW + (x0 + x)];
                    if (c.a > 180 && c.r > 190 && c.g < 120 && c.b < 120 && c.r - c.g > 110) { sx += x; sy += y; n++; }
                }
            if (n >= 6)
            {
                Vector2 pivotPx = s.pivot - (s.textureRectOffset);
                result = new Vector2(((float)(sx / n) - pivotPx.x) / s.pixelsPerUnit, ((float)(sy / n) - pivotPx.y) / s.pixelsPerUnit);
            }
        }
        catch (System.Exception)
        {
            if (!warnedUnreadable)
            {
                warnedUnreadable = true;
                Debug.LogWarning("Ropavejero: no puedo leer el sprite '" + s.name + "' para ubicar los ojos. " +
                                 "Activa Read/Write en su importacion (Advanced) o ajusta 'Eye Fallback'.", this);
            }
            // La textura no tiene Read/Write: se usa la cabeza
        }
        eyeCache[s] = result;
        return result;
    }

    // ---------- Recibir golpes ----------
    // Empuje sutil, sin aturdir: puede seguir atacando aunque le peguen
    protected override void TakeHit(int damage, Vector2 direction, float knockbackMultiplier = 1f, float feelMultiplier = 1f)
    {
        if (defeated || phaseShifting) return;
        // Resiste mas: multiplicadores y tope por golpe (las mejoras de ataque no la acortan demasiado).
        // Lo que sobra en fracciones se acumula para el siguiente golpe.
        float raw = damage * damageTaken * (rageOn ? rageDamageTaken : 1f) * (vulnerable ? vulnerableDamageMultiplier : 1f);
        raw = Mathf.Min(raw, vulnerable ? maxDamagePerVulnerableHit : maxDamagePerHit);
        damageCarry += raw;
        int dmg = Mathf.FloorToInt(damageCarry + 0.0001f);
        damageCarry -= dmg;
        health -= dmg;
        if (!twoPhases && !rageTriggered && health > 0 && health <= maxHealth * enrageAt)
        {
            rageTriggered = true;
            pendingRage = true;                              // grita de rabia apenas termine lo que esta haciendo
        }
        knockVelocity = direction * hitKnockback * knockbackMultiplier;

        if (flasher != null) flasher.Flash(hitFlashTime);
        if (juice != null) juice.Play("Hit", Vector2.zero, 0f, 0.5f);
        if (GameFeel.Instance != null) GameFeel.Instance.EnemyHit(direction, feelMultiplier * hitFeelBoost);
        Vfx.Play(VfxKind.HitEnemy, body != null ? (Vector2)body.bounds.center : rb.position, direction,
                 hitVfxScale * (feelMultiplier > 1f ? 1.6f : 1.2f));
        HitFx.EnemyHit(body != null ? (Vector2)body.bounds.center : rb.position, direction, feelMultiplier > 1f, true,
                       body != null ? Mathf.Clamp(Mathf.Max(body.bounds.size.x, body.bounds.size.y) * 0.75f, 1.6f, 3.5f) : 2.2f);
        if (BossHealthBar.Instance != null) BossHealthBar.Instance.SetValue((float)Mathf.Max(0, health) / maxHealth);
        Sfx.Play(SfxId.BossHit, rb.position, 1f, vulnerable ? 0.9f : 1f);

        if (health <= 0)
        {
            if (twoPhases && !rageTriggered) StartPhaseTwo();      // primera vida: "muere" y vuelve con rabia
            else Defeat(direction);
        }
    }

    // ---------- Segunda vida ----------
    void StartPhaseTwo()
    {
        rageTriggered = true;
        pendingRage = false;
        phaseShifting = true;
        health = 0;
        StopAllCoroutines();
        mode = Mode.Busy;
        vulnerable = false;
        HideTelegraphs();
        ClearProjectiles();
        KillMinions(true);
        if (sack != null) sack.HideNow();
        roaring = false;
        walkingNow = false;
        SetPose(null);
        if (juice != null) juice.ClearOverlay();
        StartCoroutine(PhaseTwoRoutine());
    }

    // Zoom -> camara lenta -> tiembla y parpadea como si fuera a explotar -> se queda quieto (silencio)
    // -> se levanta gritando con rabia mientras la barra de vida se llena -> sigue la pelea
    IEnumerator PhaseTwoRoutine()
    {
        if (BossHealthBar.Instance != null) BossHealthBar.Instance.SetValue(0f);
        Sfx.Play(SfxId.BossDefeatRumble, rb.position);

        var cinematic = RoomCompleteCinematic.Instance;
        bool focused = cinematic != null && cinematic.BeginFocus(FocusPoint, phaseZoom, defeatHitShake, defeatHitStop);
        yield return WaitReal(defeatHitStop + 0.02f);

        // Falsa muerte: igual que la derrota, pero sin explotar
        float t = 0f, nextPuff = 0.3f;
        while (t < fakeDeathTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / fakeDeathTime);
            Time.timeScale = t < defeatSlowTime ? defeatSlowScale : 1f;
            if (juice != null)
            {
                float n = Time.unscaledTime * 35f;
                Vector2 jitter = new Vector2(Mathf.PerlinNoise(n, 3.1f) - 0.5f, Mathf.PerlinNoise(7.7f, n) - 0.5f) * 2f * maxShakeOffset * k;
                float rot = (Mathf.PerlinNoise(n, 11.3f) - 0.5f) * 2f * maxShakeRotation * k;
                float pulse = Mathf.Sin(t * Mathf.Lerp(6f, 22f, k)) * maxPulseStretch * k;
                juice.SetOverlay(rot, pulse, jitter);
            }
            if (flasher != null)
            {
                float freq = Mathf.Lerp(blinkSpeed.x, blinkSpeed.y, k * k);
                float wave = 0.5f + 0.5f * Mathf.Sin(t * freq * Mathf.PI * 2f);
                flasher.SetFlashAmount(wave * Mathf.Lerp(0.25f, 1f, k));
            }
            if (t >= nextPuff)
            {
                Vfx.Play(VfxKind.Dust, rb.position + Random.insideUnitCircle * 0.6f, Vector2.up, Mathf.Lerp(0.6f, 1.2f, k));
                nextPuff = t + Mathf.Lerp(0.35f, 0.1f, k);
            }
            yield return null;
        }
        Time.timeScale = 1f;

        // Se detiene de golpe: quieto, cabizbajo y en silencio
        if (juice != null) juice.ClearOverlay();
        if (flasher != null) flasher.SetFlashAmount(0f);
        SetPose(stunnedSprite != null ? stunnedSprite : sackThrowSprite);
        Punch(-0.3f);
        Vfx.Play(VfxKind.Dust, rb.position, Vector2.up, 1.5f);
        yield return WaitReal(fakeDeathPause);

        // Se levanta gritando con rabia: aura, ojos, ondas, y la vida vuelve a llenarse
        EyeChin();
        StartRoar(false, Mathf.Min(1f, roarShake * 1.4f));
        SetRage(true, false);
        Vfx.Play(VfxKind.Explosion, FocusPoint, Vector2.zero, 1.2f);
        float r = 0f, nextWave = 0.7f;
        while (r < refillTime)
        {
            r += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(r / refillTime);
            float eased = 1f - (1f - k) * (1f - k);
            health = Mathf.Max(1, Mathf.RoundToInt(maxHealth * eased));
            if (BossHealthBar.Instance != null) BossHealthBar.Instance.SetValue(eased);
            if (r >= nextWave && r < refillTime - 0.3f)
            {
                nextWave = r + 0.7f;                         // otra onda mientras sigue gritando
                StartCoroutine(Shockwave(rb.position + Vector2.up * 0.3f, shockwaveRadius * 0.7f, shockwaveTime));
                if (GameFeel.Instance != null) GameFeel.Instance.AddShake(0.25f);
            }
            yield return null;
        }
        health = maxHealth;
        if (BossHealthBar.Instance != null) BossHealthBar.Instance.SetValue(1f);
        EndRoar();

        if (focused && cinematic != null) yield return cinematic.EndFocus(true);
        damageCarry = 0f;
        phaseShifting = false;
        mode = Mode.Idle;
        StartCoroutine(Brain());
    }

    // ---------- Derrota ----------
    protected override void Defeat(Vector2 direction)
    {
        defeated = true;
        NotifyDefeated();
        StopAllCoroutines();
        mode = Mode.Idle;
        vulnerable = false;
        HideTelegraphs();
        ClearProjectiles();
        KillMinions(true);
        if (sack != null) sack.HideNow();
        if (body != null) body.enabled = false;
        roaring = false;
        SetRage(false, true);
        SetPose(null);
        if (juice != null) juice.ClearOverlay();
        StartCoroutine(DefeatRoutine());
    }

    // Enfoque -> camara lenta -> tiembla, se estira y parpadea cada vez mas fuerte -> explota -> fundido a negro -> victoria
    IEnumerator DefeatRoutine()
    {
        if (BossHealthBar.Instance != null) BossHealthBar.Instance.SetValue(0f);
        Sfx.StopMusic(1.2f);                              // la musica del jefe se apaga; suena el rumor de la explosion
        Sfx.Play(SfxId.BossDefeatRumble, rb.position);

        var cinematic = RoomCompleteCinematic.Instance;
        bool focused = cinematic != null && cinematic.BeginFocus(FocusPoint, defeatZoom, defeatHitShake, defeatHitStop);
        yield return WaitReal(defeatHitStop + 0.02f);

        float t = 0f;
        float nextPuff = 0.3f;
        while (t < buildUpTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / buildUpTime);

            // Camara lenta solo al principio
            Time.timeScale = t < defeatSlowTime ? defeatSlowScale : 1f;

            // Temblor + squash & stretch que crecen
            if (juice != null)
            {
                float n = Time.unscaledTime * 35f;
                Vector2 jitter = new Vector2(Mathf.PerlinNoise(n, 3.1f) - 0.5f, Mathf.PerlinNoise(7.7f, n) - 0.5f) * 2f * maxShakeOffset * k;
                float rot = (Mathf.PerlinNoise(n, 11.3f) - 0.5f) * 2f * maxShakeRotation * k;
                float pulse = Mathf.Sin(t * Mathf.Lerp(6f, 22f, k)) * maxPulseStretch * k;
                juice.SetOverlay(rot, pulse, jitter);
            }

            // Parpadeo blanco cada vez mas rapido y mas intenso
            if (flasher != null)
            {
                float freq = Mathf.Lerp(blinkSpeed.x, blinkSpeed.y, k * k);
                float wave = 0.5f + 0.5f * Mathf.Sin(t * freq * Mathf.PI * 2f);
                flasher.SetFlashAmount(wave * Mathf.Lerp(0.25f, 1f, k));
            }

            // Bocanadas de polvo cada vez mas seguidas
            if (t >= nextPuff)
            {
                Vfx.Play(VfxKind.Dust, rb.position + Random.insideUnitCircle * 0.6f, Vector2.up, Mathf.Lerp(0.6f, 1.2f, k));
                nextPuff = t + Mathf.Lerp(0.35f, 0.1f, k);
            }
            yield return null;
        }
        Time.timeScale = 1f;

        // Explosion
        if (juice != null) juice.ClearOverlay();
        if (flasher != null) flasher.SetFlashAmount(0f);
        Vfx.Play(VfxKind.Explosion, FocusPoint, Vector2.zero, explosionScale);
        Sfx.Play(SfxId.BossExplosion, FocusPoint);
        LightingDirector.FlashGlobal(defeatGlobalFlash, 0.9f);
        LightingDirector.Pulse(2f, 0.4f, 0.6f);
        HitFx.LightBurst(FocusPoint, new Color(1f, 0.55f, 0.35f), 6f, 9f, 0.7f, true);
        HitFx.Flash(FocusPoint, new Color(1f, 0.5f, 0.3f), 1.6f);
        HitFx.BoltBurst(FocusPoint, 4f, boltColor, 14, 0.4f, 0.14f);
        SpawnRocks(FocusPoint, defeatRocks, 3f, 8f);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(defeatExtraShake);
        if (bossPoofScale > 0f) Vfx.Play(VfxKind.Poof, FocusPoint, Vector2.up, bossPoofScale);
        if (GameFeel.Instance != null) GameFeel.Instance.AddShake(explosionShake);
        if (sr != null) sr.enabled = false;               // el jefe desaparece en la explosion
        if (BossHealthBar.Instance != null) BossHealthBar.Instance.Hide();

        yield return WaitReal(afterExplosion);

        // Fundido a negro -> pantalla de victoria -> se aclara
        var gm = GameManager.Instance;
        System.Action onBlack = () =>
        {
            if (focused && cinematic != null) cinematic.EndFocusImmediate();
            if (gm != null) gm.OnBossDefeated();
            if (sr != null) sr.enabled = true;            // para el proximo reinicio
            gameObject.SetActive(false);
        };

        ScreenFader fader = ScreenFader.Instance;
        // Si despues vienen los creditos, la pantalla se queda en negro (no se vuelve a aclarar)
        bool toCredits = gm != null && gm.GoesToCredits;
        if (fader != null && !fader.IsBusy) fader.FadeOutThen(onBlack, !toCredits);
        else onBlack();
    }

    static IEnumerator WaitReal(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    // ---------- Ayudantes ----------
    // Espera que solo avanza mientras se juega y el jugador esta vivo (se pausa en transiciones y al morir)
    IEnumerator WaitActive(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (GameIsPlaying && PlayerAlive) t += Time.deltaTime;
            yield return null;
        }
    }

    Vector2 AimDir()
    {
        Vector2 d = PlayerCenter - rb.position;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
    }

    Vector2 ClampToRoom(Vector2 p, float margin)
    {
        if (room == null) return p;
        Vector2 c = room.CameraPosition;
        Vector2 half = room.ViewSize * 0.5f - Vector2.one * margin;
        return new Vector2(Mathf.Clamp(p.x, c.x - half.x, c.x + half.x), Mathf.Clamp(p.y, c.y - half.y, c.y + half.y));
    }

    TelegraphHandle Track(TelegraphHandle h)
    {
        if (h != null) telegraphs.Add(h);
        return h;
    }

    void HideTelegraphs()
    {
        foreach (var h in telegraphs) if (h != null) h.Hide();
        telegraphs.Clear();
    }

    int AliveMinions()
    {
        minions.RemoveAll(m => m == null || !m.gameObject.activeSelf);
        return minions.Count;
    }

    void KillMinions(bool puff)
    {
        foreach (var m in minions)
        {
            if (m == null) continue;
            if (puff && m.gameObject.activeSelf) Vfx.Play(VfxKind.Dust, m.transform.position, Vector2.up, 1.2f);
            Destroy(m.gameObject);
        }
        minions.Clear();
    }

    void RestoreSprite() => SetPose(null);

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, nearDistance);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, farDistance);
    }
}