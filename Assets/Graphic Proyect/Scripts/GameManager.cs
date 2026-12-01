using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public DayAndNightCycle dayAndNightCycle;
    void Start()
    {
        if(Instance!= null && Instance !=this) 
        {
            Destroy(gameObject);
            return;       
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
}
