using UnityEngine;

public class PinchRotateScale : MonoBehaviour
{
    float initialDistance;
    Vector3 initialScale;
    float rotationSpeed = 0.2f;

    void Update()
    {
        if (Input.touchCount == 2)
        {
            Touch t0 = Input.GetTouch(0);
            Touch t1 = Input.GetTouch(1);

            // SCALE
            float curDist = Vector2.Distance(t0.position, t1.position);
            if (t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
            {
                initialDistance = curDist;
                initialScale = transform.localScale;
            }
            else
            {
                if (Mathf.Approximately(initialDistance, 0)) return;
                float scaleFactor = curDist / initialDistance;
                transform.localScale = initialScale * scaleFactor;
            }

            // ROTATE by twist (difference in angle)
            Vector2 prev0 = t0.position - t0.deltaPosition;
            Vector2 prev1 = t1.position - t1.deltaPosition;
            float anglePrev = Mathf.Atan2(prev1.y - prev0.y, prev1.x - prev0.x) * Mathf.Rad2Deg;
            float angleNow = Mathf.Atan2(t1.position.y - t0.position.y, t1.position.x - t0.position.x) * Mathf.Rad2Deg;
            float delta = angleNow - anglePrev;
            transform.Rotate(0, 0, -delta * rotationSpeed, Space.Self);
        }
    }
}
