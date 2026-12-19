namespace Entities.Account
{
    public class MySalt
    {
        public byte[] Salt = new byte[] { 85, 42, 5, 65, 6 };
        public byte[] NewSalt(byte[] oldSalt)
        {
            byte[] newSalt = new byte[0];
            foreach (var item in oldSalt)
            {
                newSalt = AddByteToArray(newSalt, item);
            }
            foreach (var item in Salt)
            {
                newSalt = AddByteToArray(newSalt, item);
            }
            return newSalt;
        }

        public byte[] AddByteToArray(byte[] bArray, byte newByte)
        {
            byte[] newArray = new byte[bArray.Length + 1];
            bArray.CopyTo(newArray, 1);
            newArray[0] = newByte;
            return newArray;
        }
    }
}
