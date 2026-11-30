using System;
using System.Collections.Generic;
using UnityEngine;

// Examen opcional de certificación con temporizador.
// Cada examen define su propio tiempo: algunos dan más y otros menos.
public class ExamController : MonoBehaviour
{
    [Serializable]
    public class Question
    {
        [TextArea] public string text;
        public string[] options;
        public int correctIndex;
    }

    [Serializable]
    public class ExamDefinition
    {
        public string certificationId;
        public float timeLimitSeconds = 90f;
        [Range(0, 1)] public float passRatio = 0.7f;
        public List<Question> questions = new List<Question>();
    }

    public event Action<float> TimeChanged;              // segundos restantes
    public event Action<bool, string> Finished;          // (aprobó, certificationId)

    ExamDefinition exam;
    int currentIndex;
    int correctAnswers;
    float timeLeft;
    bool running;

    public bool IsRunning => running;
    public Question CurrentQuestion => exam != null && currentIndex < exam.questions.Count
        ? exam.questions[currentIndex] : null;

    public void Begin(ExamDefinition definition)
    {
        exam = definition;
        currentIndex = 0;
        correctAnswers = 0;
        timeLeft = exam.timeLimitSeconds;
        running = true;
    }

    void Update()
    {
        if (!running) return;

        timeLeft -= Time.deltaTime;
        TimeChanged?.Invoke(Mathf.Max(0f, timeLeft));

        if (timeLeft <= 0f)
            Finish(timedOut: true);
    }

    // Devuelve true si la respuesta fue correcta.
    public bool Answer(int optionIndex)
    {
        if (!running || CurrentQuestion == null) return false;

        bool correct = optionIndex == CurrentQuestion.correctIndex;
        if (correct) correctAnswers++;

        currentIndex++;
        if (currentIndex >= exam.questions.Count)
            Finish(timedOut: false);

        return correct;
    }

    void Finish(bool timedOut)
    {
        running = false;
        float ratio = exam.questions.Count == 0 ? 0f : (float)correctAnswers / exam.questions.Count;
        bool passed = !timedOut && ratio >= exam.passRatio;
        Finished?.Invoke(passed, exam.certificationId);
    }
}
