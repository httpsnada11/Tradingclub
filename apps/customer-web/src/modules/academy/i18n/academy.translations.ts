import { Translations } from '../../../shared/i18n/languages';
import { ContentLanguage } from '../types/academy.types';

export const academyTranslations: Translations = {
  en: {
    'module.academy.name': 'Academy',
    'module.academy.description': 'Guided courses, lessons, quizzes and certificates to build your trading knowledge.',
  },
};

export type AcademyContentKey =
  | 'academy.title'
  | 'academy.lang.aria'
  | 'academy.language.en'
  | 'academy.language.es'
  | 'academy.nav.home'
  | 'academy.nav.courses'
  | 'academy.nav.myCourses'
  | 'academy.nav.back'
  | 'academy.error.title'
  | 'academy.error.message'
  | 'academy.error.retry'
  | 'academy.empty.title'
  | 'academy.empty.message'
  | 'academy.loading'
  | 'academy.home.continueLabel'
  | 'academy.home.start'
  | 'academy.home.continue'
  | 'academy.home.progress'
  | 'academy.home.streak'
  | 'academy.home.streakDays'
  | 'academy.home.points'
  | 'academy.home.todayGain'
  | 'academy.home.coursesCompleted'
  | 'academy.home.of'
  | 'academy.home.missions'
  | 'academy.home.missionProgress'
  | 'academy.home.claim'
  | 'academy.home.claimed'
  | 'academy.home.locked'
  | 'academy.home.pointsChart'
  | 'academy.home.dailyGoal'
  | 'academy.home.otherCourses'
  | 'academy.home.certificates'
  | 'academy.home.noCertificates'
  | 'academy.home.viewCertificate'
  | 'academy.courses.title'
  | 'academy.courses.subtitle'
  | 'academy.courses.myTitle'
  | 'academy.courses.mySubtitle'
  | 'academy.courses.lessons'
  | 'academy.courses.completedTag'
  | 'academy.courses.open'
  | 'academy.courses.searchLabel'
  | 'academy.courses.searchPlaceholder'
  | 'academy.courses.levelLabel'
  | 'academy.courses.level.all'
  | 'academy.courses.level.beginner'
  | 'academy.courses.level.intermediate'
  | 'academy.courses.level.advanced'
  | 'academy.courses.languageLabel'
  | 'academy.courses.language.all'
  | 'academy.courses.minutes'
  | 'academy.courses.languages'
  | 'academy.courses.resultCount'
  | 'academy.courses.emptyFiltersTitle'
  | 'academy.courses.emptyFiltersMessage'
  | 'academy.courses.clearFilters'
  | 'academy.myCourses.pickupTitle'
  | 'academy.myCourses.nextLesson'
  | 'academy.myCourses.inProgress'
  | 'academy.myCourses.emptyTitle'
  | 'academy.myCourses.emptyMessage'
  | 'academy.myCourses.browseCourses'
  | 'academy.myCourses.start'
  | 'academy.course.lessons'
  | 'academy.course.quizzes'
  | 'academy.course.lessonDuration'
  | 'academy.course.available'
  | 'academy.course.locked'
  | 'academy.course.completed'
  | 'academy.course.quizPass'
  | 'academy.course.startQuiz'
  | 'academy.player.videoComingSoon'
  | 'academy.player.videoComingSoonHint'
  | 'academy.player.markComplete'
  | 'academy.player.unavailableTitle'
  | 'academy.player.unavailableMessage'
  | 'academy.player.retry'
  | 'academy.player.loading'
  | 'academy.player.previous'
  | 'academy.player.next'
  | 'academy.player.lessonList'
  | 'academy.player.completed'
  | 'academy.player.progressSaved'
  | 'academy.player.progressError'
  | 'academy.player.videoAria'
  | 'academy.quiz.title'
  | 'academy.quiz.question'
  | 'academy.quiz.submit'
  | 'academy.quiz.submitting'
  | 'academy.quiz.retry'
  | 'academy.quiz.passed'
  | 'academy.quiz.failed'
  | 'academy.quiz.score'
  | 'academy.quiz.passMark'
  | 'academy.quiz.reviewTitle'
  | 'academy.quiz.reviewHint'
  | 'academy.quiz.yourAnswer'
  | 'academy.quiz.noAnswer'
  | 'academy.quiz.selectAnswer'
  | 'academy.certificate.title'
  | 'academy.certificate.awardedTo'
  | 'academy.certificate.course'
  | 'academy.certificate.issued'
  | 'academy.certificate.code'
  | 'academy.certificate.verifyNote'
  | 'academy.certificate.downloadPdf'
  | 'academy.certificate.downloading'
  | 'academy.certificate.downloadError'
  | 'academy.duration.minutes'
  | 'academy.duration.seconds';

type AcademyContentDictionary = Record<AcademyContentKey, string>;

export const academyContent: Record<ContentLanguage, AcademyContentDictionary> = {
  en: {
    'academy.title': 'Academy',
    'academy.lang.aria': 'Content language',
    'academy.language.en': 'English',
    'academy.language.es': 'Spanish',
    'academy.nav.home': 'Home',
    'academy.nav.courses': 'All courses',
    'academy.nav.myCourses': 'My courses',
    'academy.nav.back': 'Back',
    'academy.error.title': 'Something went wrong',
    'academy.error.message': 'We could not load this section. Please try again.',
    'academy.error.retry': 'Retry',
    'academy.empty.title': 'Nothing here yet',
    'academy.empty.message': 'Start a course to see your progress here.',
    'academy.loading': 'Loading…',
    'academy.home.continueLabel': 'Continue learning',
    'academy.home.start': 'Start',
    'academy.home.continue': 'Continue',
    'academy.home.progress': '{done} of {total} lessons',
    'academy.home.streak': 'Study streak',
    'academy.home.streakDays': '{count} day(s)',
    'academy.home.points': 'Points',
    'academy.home.todayGain': '+{count} today',
    'academy.home.coursesCompleted': 'Courses completed',
    'academy.home.of': '{done} of {total}',
    'academy.home.missions': 'Missions',
    'academy.home.missionProgress': '{current} / {target}',
    'academy.home.claim': 'Claim',
    'academy.home.claimed': 'Claimed',
    'academy.home.locked': 'Not yet available',
    'academy.home.pointsChart': 'Points per day (last 14 days)',
    'academy.home.dailyGoal': 'Daily goal: {points} pts',
    'academy.home.otherCourses': 'Your other courses',
    'academy.home.certificates': 'Certificates',
    'academy.home.noCertificates': 'Complete a course to earn your first certificate.',
    'academy.home.viewCertificate': 'View',
    'academy.courses.title': 'All courses',
    'academy.courses.subtitle': 'Browse the full catalogue and pick up where you left off.',
    'academy.courses.myTitle': 'My courses',
    'academy.courses.mySubtitle': 'Courses you have started or finished.',
    'academy.courses.lessons': '{count} lessons',
    'academy.courses.completedTag': 'Completed',
    'academy.courses.open': 'Open course',
    'academy.courses.searchLabel': 'Search courses',
    'academy.courses.searchPlaceholder': 'Search by title or topic…',
    'academy.courses.levelLabel': 'Filter by level',
    'academy.courses.level.all': 'All levels',
    'academy.courses.level.beginner': 'Beginner',
    'academy.courses.level.intermediate': 'Intermediate',
    'academy.courses.level.advanced': 'Advanced',
    'academy.courses.languageLabel': 'Available in',
    'academy.courses.language.all': 'All languages',
    'academy.courses.minutes': '{count} min',
    'academy.courses.languages': 'Languages: {codes}',
    'academy.courses.resultCount': '{count} course(s)',
    'academy.courses.emptyFiltersTitle': 'No courses match your filters',
    'academy.courses.emptyFiltersMessage': 'Try a different search or reset the filters to see the full catalogue.',
    'academy.courses.clearFilters': 'Clear filters',
    'academy.myCourses.pickupTitle': 'Pick up where you left off',
    'academy.myCourses.nextLesson': 'Next: {title}',
    'academy.myCourses.inProgress': 'In progress ({count})',
    'academy.myCourses.emptyTitle': 'Your courses will appear here',
    'academy.myCourses.emptyMessage': 'Start any course and we will keep your place so you can continue anytime.',
    'academy.myCourses.browseCourses': 'Browse courses',
    'academy.myCourses.start': 'Start',
    'academy.course.lessons': 'Lessons',
    'academy.course.quizzes': 'Quizzes',
    'academy.course.lessonDuration': '{minutes} min',
    'academy.course.available': 'Available',
    'academy.course.locked': 'Locked',
    'academy.course.completed': 'Completed',
    'academy.course.quizPass': 'Pass at {percent}%',
    'academy.course.startQuiz': 'Take quiz',
    'academy.player.videoComingSoon': 'Video coming soon',
    'academy.player.videoComingSoonHint': 'This lesson is text-based for now. You can mark it as complete when you are ready.',
    'academy.player.markComplete': 'Mark as complete',
    'academy.player.unavailableTitle': 'Video is temporarily unavailable',
    'academy.player.unavailableMessage': 'We could not load the video right now. Please try again in a moment.',
    'academy.player.retry': 'Retry',
    'academy.player.loading': 'Loading video…',
    'academy.player.previous': 'Previous lesson',
    'academy.player.next': 'Next lesson',
    'academy.player.lessonList': 'Lessons in this course',
    'academy.player.completed': 'Completed',
    'academy.player.progressSaved': 'Progress saved',
    'academy.player.progressError': 'We could not save your progress.',
    'academy.player.videoAria': 'Lesson video player',
    'academy.quiz.title': 'Quiz',
    'academy.quiz.question': 'Question {current} of {total}',
    'academy.quiz.submit': 'Submit answers',
    'academy.quiz.submitting': 'Submitting…',
    'academy.quiz.retry': 'Try again',
    'academy.quiz.passed': 'Passed',
    'academy.quiz.failed': 'Not passed yet',
    'academy.quiz.score': 'Your score: {score}%',
    'academy.quiz.passMark': 'Pass mark: {percent}%',
    'academy.quiz.reviewTitle': 'Review your answers',
    'academy.quiz.reviewHint': 'Revisit the lesson and try again to strengthen what you learned.',
    'academy.quiz.yourAnswer': 'Your answer: {answer}',
    'academy.quiz.noAnswer': 'No answer selected',
    'academy.quiz.selectAnswer': 'Choose an answer before submitting.',
    'academy.certificate.title': 'Certificate of completion',
    'academy.certificate.awardedTo': 'Awarded to',
    'academy.certificate.course': 'Course',
    'academy.certificate.issued': 'Issued on',
    'academy.certificate.code': 'Verification code',
    'academy.certificate.verifyNote': 'Use this code to verify the certificate.',
    'academy.certificate.downloadPdf': 'Download PDF',
    'academy.certificate.downloading': 'Preparing PDF…',
    'academy.certificate.downloadError': 'We could not download the PDF. Please try again.',
    'academy.duration.minutes': '{count} min',
    'academy.duration.seconds': '{count} s',
  },
  es: {
    'academy.title': 'Academia',
    'academy.lang.aria': 'Idioma del contenido',
    'academy.language.en': 'Inglés',
    'academy.language.es': 'Español',
    'academy.nav.home': 'Inicio',
    'academy.nav.courses': 'Todos los cursos',
    'academy.nav.myCourses': 'Mis cursos',
    'academy.nav.back': 'Volver',
    'academy.error.title': 'Algo salió mal',
    'academy.error.message': 'No pudimos cargar esta sección. Inténtalo de nuevo.',
    'academy.error.retry': 'Reintentar',
    'academy.empty.title': 'Todavía no hay nada aquí',
    'academy.empty.message': 'Empieza un curso para ver tu progreso aquí.',
    'academy.loading': 'Cargando…',
    'academy.home.continueLabel': 'Continúa aprendiendo',
    'academy.home.start': 'Empezar',
    'academy.home.continue': 'Continuar',
    'academy.home.progress': '{done} de {total} lecciones',
    'academy.home.streak': 'Racha de estudio',
    'academy.home.streakDays': '{count} día(s)',
    'academy.home.points': 'Puntos',
    'academy.home.todayGain': '+{count} hoy',
    'academy.home.coursesCompleted': 'Cursos completados',
    'academy.home.of': '{done} de {total}',
    'academy.home.missions': 'Misiones',
    'academy.home.missionProgress': '{current} / {target}',
    'academy.home.claim': 'Reclamar',
    'academy.home.claimed': 'Reclamada',
    'academy.home.locked': 'Aún no disponible',
    'academy.home.pointsChart': 'Puntos por día (últimos 14 días)',
    'academy.home.dailyGoal': 'Meta diaria: {points} pts',
    'academy.home.otherCourses': 'Tus otros cursos',
    'academy.home.certificates': 'Certificados',
    'academy.home.noCertificates': 'Completa un curso para obtener tu primer certificado.',
    'academy.home.viewCertificate': 'Ver',
    'academy.courses.title': 'Todos los cursos',
    'academy.courses.subtitle': 'Explora el catálogo completo y retoma donde lo dejaste.',
    'academy.courses.myTitle': 'Mis cursos',
    'academy.courses.mySubtitle': 'Cursos que has empezado o terminado.',
    'academy.courses.lessons': '{count} lecciones',
    'academy.courses.completedTag': 'Completado',
    'academy.courses.open': 'Abrir curso',
    'academy.courses.searchLabel': 'Buscar cursos',
    'academy.courses.searchPlaceholder': 'Busca por título o tema…',
    'academy.courses.levelLabel': 'Filtrar por nivel',
    'academy.courses.level.all': 'Todos los niveles',
    'academy.courses.level.beginner': 'Inicial',
    'academy.courses.level.intermediate': 'Intermedio',
    'academy.courses.level.advanced': 'Avanzado',
    'academy.courses.languageLabel': 'Disponible en',
    'academy.courses.language.all': 'Todos los idiomas',
    'academy.courses.minutes': '{count} min',
    'academy.courses.languages': 'Idiomas: {codes}',
    'academy.courses.resultCount': '{count} curso(s)',
    'academy.courses.emptyFiltersTitle': 'Ningún curso coincide con los filtros',
    'academy.courses.emptyFiltersMessage': 'Prueba otra búsqueda o restablece los filtros para ver todo el catálogo.',
    'academy.courses.clearFilters': 'Quitar filtros',
    'academy.myCourses.pickupTitle': 'Retoma donde lo dejaste',
    'academy.myCourses.nextLesson': 'Siguiente: {title}',
    'academy.myCourses.inProgress': 'En curso ({count})',
    'academy.myCourses.emptyTitle': 'Tus cursos aparecerán aquí',
    'academy.myCourses.emptyMessage': 'Empieza cualquier curso y guardaremos tu progreso para que puedas continuar cuando quieras.',
    'academy.myCourses.browseCourses': 'Explorar cursos',
    'academy.myCourses.start': 'Empezar',
    'academy.course.lessons': 'Lecciones',
    'academy.course.quizzes': 'Cuestionarios',
    'academy.course.lessonDuration': '{minutes} min',
    'academy.course.available': 'Disponible',
    'academy.course.locked': 'Bloqueada',
    'academy.course.completed': 'Completada',
    'academy.course.quizPass': 'Aprobado a partir de {percent}%',
    'academy.course.startQuiz': 'Hacer cuestionario',
    'academy.player.videoComingSoon': 'Vídeo próximamente',
    'academy.player.videoComingSoonHint': 'Por ahora esta lección es de texto. Puedes marcarla como completada cuando quieras.',
    'academy.player.markComplete': 'Marcar como completada',
    'academy.player.unavailableTitle': 'El vídeo no está disponible temporalmente',
    'academy.player.unavailableMessage': 'No pudimos cargar el vídeo ahora mismo. Inténtalo de nuevo en un momento.',
    'academy.player.retry': 'Reintentar',
    'academy.player.loading': 'Cargando vídeo…',
    'academy.player.previous': 'Lección anterior',
    'academy.player.next': 'Lección siguiente',
    'academy.player.lessonList': 'Lecciones de este curso',
    'academy.player.completed': 'Completada',
    'academy.player.progressSaved': 'Progreso guardado',
    'academy.player.progressError': 'No pudimos guardar tu progreso.',
    'academy.player.videoAria': 'Reproductor de vídeo de la lección',
    'academy.quiz.title': 'Cuestionario',
    'academy.quiz.question': 'Pregunta {current} de {total}',
    'academy.quiz.submit': 'Enviar respuestas',
    'academy.quiz.submitting': 'Enviando…',
    'academy.quiz.retry': 'Intentar de nuevo',
    'academy.quiz.passed': 'Aprobado',
    'academy.quiz.failed': 'Aún no aprobado',
    'academy.quiz.score': 'Tu puntuación: {score}%',
    'academy.quiz.passMark': 'Mínimo para aprobar: {percent}%',
    'academy.quiz.reviewTitle': 'Revisa tus respuestas',
    'academy.quiz.reviewHint': 'Vuelve a la lección e inténtalo de nuevo para reforzar lo aprendido.',
    'academy.quiz.yourAnswer': 'Tu respuesta: {answer}',
    'academy.quiz.noAnswer': 'Sin respuesta seleccionada',
    'academy.quiz.selectAnswer': 'Elige una respuesta antes de enviar.',
    'academy.certificate.title': 'Certificado de finalización',
    'academy.certificate.awardedTo': 'Otorgado a',
    'academy.certificate.course': 'Curso',
    'academy.certificate.issued': 'Emitido el',
    'academy.certificate.code': 'Código de verificación',
    'academy.certificate.verifyNote': 'Usa este código para verificar el certificado.',
    'academy.certificate.downloadPdf': 'Descargar PDF',
    'academy.certificate.downloading': 'Preparando PDF…',
    'academy.certificate.downloadError': 'No pudimos descargar el PDF. Inténtalo de nuevo.',
    'academy.duration.minutes': '{count} min',
    'academy.duration.seconds': '{count} s',
  },
};
