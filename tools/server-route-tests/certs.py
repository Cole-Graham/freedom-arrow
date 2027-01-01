# a test authority of our own and a certificate for each address; "wrong" is a certificate nobody trusts (a filter that answers over TLS)
import datetime as D
from cryptography import x509;from cryptography.x509.oid import NameOID;from cryptography.hazmat.primitives import hashes,serialization as s;from cryptography.hazmat.primitives.asymmetric import ec
import ipaddress
now=D.datetime(2026,12,1);end=now+D.timedelta(days=365);N=lambda c:x509.Name([x509.NameAttribute(NameOID.COMMON_NAME,c)])
def make(cn,names,ca=None):
    k=ec.generate_private_key(ec.SECP256R1());b=x509.CertificateBuilder().subject_name(N(cn)).issuer_name(ca[0].subject if ca else N(cn)).public_key(k.public_key()).serial_number(x509.random_serial_number()).not_valid_before(now).not_valid_after(end)
    b=b.add_extension(x509.BasicConstraints(ca is None and not names,None),True)
    if names:b=b.add_extension(x509.SubjectAlternativeName([x509.IPAddress(ipaddress.ip_address(n)) if n[0].isdigit() else x509.DNSName(n) for n in names]),False)
    return b.sign(ca[1] if ca else k,hashes.SHA256()),k
ca=make('FA test CA',[]);open('ca.pem','wb').write(ca[0].public_bytes(s.Encoding.PEM))
for f,n in (('main','freedomarrow.app'),('worker','fa-mirror.freedomarrow.workers.dev'),('third','198.51.100.7')):
    c,k=make(n,[n],ca);open(f+'.pem','wb').write(c.public_bytes(s.Encoding.PEM)+k.private_bytes(s.Encoding.PEM,s.PrivateFormat.PKCS8,s.NoEncryption()))
c,k=make('freedomarrow.app',['freedomarrow.app']);open('wrong.pem','wb').write(c.public_bytes(s.Encoding.PEM)+k.private_bytes(s.Encoding.PEM,s.PrivateFormat.PKCS8,s.NoEncryption()))
