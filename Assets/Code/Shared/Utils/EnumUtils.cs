namespace BH.Shared.Utils
{
    public static class EnumUtils
    {
        public static bool Contains(int a, int b) => (a & b) == b;
        public static bool Equals(int a, int b)   => a == b;
        
        public static int Add(int a, int b)    => a | b;
        public static int Remove(int a, int b) => a & ~b;
        
        public static int And(int a, int b) => a & b;
        public static int Or(int a, int b)  => a | b;
    }
}