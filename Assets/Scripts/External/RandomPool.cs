using System;
using System.Collections.Generic;

namespace LostOasis
{
    public class RandomPool
    {
        private Random random;
        private List<int> ids;
        private int count;
        public RandomPool(int count)
        {
            random = new Random(DateTime.Now.Second ^ DateTime.Now.Millisecond);
            this.count = count;

            ids = new();
            Reset();
        }

        public void Reset()
        {
            ids.Clear();
            for (int i = 0; i < count; i++)
            {
                ids.Add(i);
            }
        }

        public int Get()
        {
            int rand = random.Next(0, ids.Count);
            int i = ids[rand];

            ids.RemoveAt(rand);
            if(ids.Count == 0)
            {
                Reset();
            }

            return i;
        }
    }
}