using UnityEngine;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class ScrollingText : MonoBehaviour
{
    public float scrollSpeed = 100f;

    public float spacing = 50f;

    private TextMeshProUGUI mainText;
    private RectTransform mainRect;
    private RectTransform cloneRect;
    private float totalWidth;
    private float startPos;

    private void Start()
    {
        mainText = GetComponent<TextMeshProUGUI>();
        mainRect = GetComponent<RectTransform>();

        mainText.ForceMeshUpdate();
        totalWidth = mainText.preferredWidth + spacing;

        GameObject cloneObj = Instantiate(gameObject, transform.parent);
        Destroy(cloneObj.GetComponent<ScrollingText>());

        cloneRect = cloneObj.GetComponent<RectTransform>();

        startPos = mainRect.anchoredPosition.x;
        cloneRect.anchoredPosition = new Vector2(startPos + totalWidth, mainRect.anchoredPosition.y);
    }

    private void Update()
    {
        float moveStep = scrollSpeed * Time.deltaTime;

        mainRect.anchoredPosition -= new Vector2(moveStep, 0f);
        cloneRect.anchoredPosition -= new Vector2(moveStep, 0f);

        if (mainRect.anchoredPosition.x <= startPos - totalWidth)
        {
            mainRect.anchoredPosition = new Vector2(cloneRect.anchoredPosition.x + totalWidth, mainRect.anchoredPosition.y);
        }
        if(cloneRect.anchoredPosition.x <= startPos - totalWidth)
        {
            cloneRect.anchoredPosition = new Vector2(mainRect.anchoredPosition.x + totalWidth, cloneRect.anchoredPosition.y);
        }
    }
}
